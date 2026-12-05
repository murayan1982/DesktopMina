"""DesktopMina's stdin/stdout adapter for the public Python text-chat API."""

import base64
from contextlib import redirect_stderr, redirect_stdout
import logging
import os
from pathlib import Path
import sys


ROOT = Path(__file__).resolve().parent
FRAMEWORK = ROOT / "vendor" / "ai-character-framework-6.0.0"
KEY_NAMES = {"openai": "OPENAI_API_KEY", "gemini": "GEMINI_API_KEY", "grok": "XAI_API_KEY"}


def open_session():
    if sys.version_info < (3, 10):
        return None, "python_version"
    if not (FRAMEWORK / "framework" / "__init__.py").is_file():
        return None, "framework_missing"
    if not (ROOT / "characters" / "mina" / "system.txt").is_file():
        return None, "configuration_missing"

    sys.path.insert(0, str(FRAMEWORK))
    from dotenv import load_dotenv

    load_dotenv(ROOT / ".env", override=False)
    load_dotenv(FRAMEWORK / ".env", override=False)
    provider = os.getenv("DESKTOPMINA_PROVIDER", "openai").strip().lower()
    if provider not in KEY_NAMES:
        return None, "bad_provider"
    key = os.getenv(KEY_NAMES[provider], "").strip()
    if not key or key == "your_" + KEY_NAMES[provider].lower() + "_here":
        return None, "key_" + provider

    from framework import FacadeError, __version__, create_text_chat_session

    if __version__ != "6.0.0":
        return None, "framework_version"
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


def main():
    # Only the reply or an error code crosses the process boundary.
    protocol = sys.stdout
    logging.disable(logging.CRITICAL)

    def respond(kind, payload):
        print(kind + "\t" + payload, file=protocol, flush=True)

    with open(os.devnull, "w") as discard, redirect_stdout(discard), redirect_stderr(discard):
        session = None
        try:
            for line in sys.stdin:
                if session is None:
                    session, error = open_session()
                    if error:
                        respond("error", error)
                        return

                message = base64.b64decode(line.strip(), validate=True).decode("utf-8")
                result = session.ask_result(message)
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
