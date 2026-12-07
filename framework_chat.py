"""DesktopMina's stdin/stdout adapter for the public Framework APIs."""

import base64
from contextlib import redirect_stderr, redirect_stdout
import logging
import os
from pathlib import Path
import sys
import wave


ROOT = Path(__file__).resolve().parent
FRAMEWORK = ROOT / "vendor" / "ai-character-framework-6.0.0"
KEY_NAMES = {"openai": "OPENAI_API_KEY", "gemini": "GEMINI_API_KEY", "grok": "XAI_API_KEY"}


def load_framework():
    if sys.version_info < (3, 10):
        return "python_version"
    if not (FRAMEWORK / "framework" / "__init__.py").is_file():
        return "framework_missing"

    sys.path.insert(0, str(FRAMEWORK))
    from dotenv import load_dotenv

    load_dotenv(ROOT / ".env", override=False)
    load_dotenv(FRAMEWORK / ".env", override=False)
    from framework import __version__

    return None if __version__ == "6.0.0" else "framework_version"


def open_session():
    error = load_framework()
    if error:
        return None, error
    if not (ROOT / "characters" / "mina" / "system.txt").is_file():
        return None, "configuration_missing"

    provider = os.getenv("DESKTOPMINA_PROVIDER", "openai").strip().lower()
    if provider not in KEY_NAMES:
        return None, "bad_provider"
    key = os.getenv(KEY_NAMES[provider], "").strip()
    if not key or key == "your_" + KEY_NAMES[provider].lower() + "_here":
        return None, "key_" + provider

    from framework import FacadeError, create_text_chat_session

    try:
        return create_text_chat_session(
            preset="text_chat",
            character_name="mina",
            provider=provider,
            model=os.getenv("DESKTOPMINA_MODEL", "").strip() or None,
            project_root=ROOT,
        ), None
    except (FacadeError, ValueError):
        return None, "configuration_missing"


def synthesize(text):
    error = load_framework()
    if error:
        return error

    from framework import VoiceOutputRequest, create_voice_output_session

    # FW owns synthesis. The host passes an empty directory dedicated to this request.
    with create_voice_output_session(
        project_root=FRAMEWORK,
        default_voice_profile_id="gentle_mina_default",
        artifact_dir=Path(os.environ["DESKTOPMINA_VOICE_REQUEST_DIR"]),
    ) as session:
        result = session.speak(VoiceOutputRequest(
            text=text, voice_profile_id="gentle_mina_default", requested_audio_format="mp3",
            utterance_purpose="chat_reply", language_code="ja",
        ))

    if (result.is_generated and result.audio_ready and result.audio_format == "mp3"
            and result.audio_handoff_kind == "audio_artifact_ref"):
        return None
    if result.request_state in {"unavailable", "skipped"}:
        if result.public_metadata.get("reason") == "provider_sdk_unavailable":
            return "voice_sdk_missing"
        return "voice_settings"
    return "voice_failed"


def decode_message(line):
    return base64.b64decode(line.strip(), validate=True).decode("utf-8")


def transcribe_audio(path):
    error = load_framework()
    if error:
        return None, error

    key = os.getenv("OPENAI_API_KEY", "").strip()
    if not key or key == "your_openai_api_key_here":
        return None, "key_openai"

    from framework import (
        VoiceInputAudioFormat,
        VoiceInputAudioSource,
        VoiceInputErrorCode,
        VoiceInputRequest,
        create_voice_input_session,
    )

    max_duration_ms = 30_000
    max_audio_bytes = 960_044  # 30 seconds of mono 16 kHz PCM16 plus the WAV header.
    if Path(path).stat().st_size > max_audio_bytes:
        return None, "invalid_audio"
    try:
        with wave.open(path, "rb") as recording:
            if (recording.getframerate(), recording.getnchannels(), recording.getsampwidth()) != (16000, 1, 2):
                return None, "invalid_audio"
            frames = recording.getnframes()
    except (wave.Error, EOFError):
        return None, "invalid_audio"
    if not 0 < frames <= 480_000:
        return None, "invalid_audio"

    audio = VoiceInputAudioSource.from_file_path(
        path,
        audio_format=VoiceInputAudioFormat.wav(
            sample_rate_hz=16000, channel_count=1, duration_ms=max(1, frames * 1000 // 16000),
            capture_owner="DesktopMina",
        ),
        language="ja",
        max_duration_ms=max_duration_ms,
    )
    # Match the destination shown in the recording UI, even if chat uses an SDK override.
    os.environ["OPENAI_BASE_URL"] = "https://api.openai.com/v1"
    with create_voice_input_session(
        project_root=FRAMEWORK, provider="openai", language="ja",
        real_stt_enabled=True, allow_provider_execution=True, private_credential=key,
        allow_provider_sdk_import=True, allow_provider_client_creation=True,
        allow_real_provider_execution=True, max_audio_bytes=max_audio_bytes,
    ) as session:
        result = session.transcribe_audio_result(
            audio, request=VoiceInputRequest(language="ja", max_duration_ms=max_duration_ms),
        )
    if not result.is_completed:
        if result.public_error_code == VoiceInputErrorCode.NO_INPUT:
            return None, "empty_transcription"
        return None, "transcription_failed"
    text = (result.text or "").strip()
    return (text, None) if text else (None, "empty_transcription")


def main():
    # Only the reply or an error code crosses the process boundary.
    protocol = sys.stdout
    logging.disable(logging.CRITICAL)

    def respond(kind, payload):
        print(kind + "\t" + payload, file=protocol, flush=True)

    with open(os.devnull, "w") as discard, redirect_stdout(discard), redirect_stderr(discard):
        session = None
        try:
            if sys.argv[1:] == ["--voice"]:
                error = synthesize(decode_message(sys.stdin.readline()))
                if error:
                    respond("error", error)
                else:
                    respond("ok", "mp3")
                return

            if sys.argv[1:] == ["--transcribe"]:
                text, error = transcribe_audio(decode_message(sys.stdin.readline()))
                if error:
                    respond("error", error)
                else:
                    respond("ok", base64.b64encode(text.encode("utf-8")).decode("ascii"))
                return

            for line in sys.stdin:
                if session is None:
                    session, error = open_session()
                    if error:
                        respond("error", error)
                        return

                result = session.ask_result(decode_message(line))
                if result.is_completed and result.text:
                    respond("ok", base64.b64encode(result.text.encode("utf-8")).decode("ascii"))
                else:
                    respond("error", result.public_error_code or "empty_response")
                    return
        except ImportError:
            respond("error", "dependencies_missing")
        except Exception:
            respond("error", "bridge_failed")
        finally:
            if session is not None:
                session.close()


if __name__ == "__main__":
    main()
