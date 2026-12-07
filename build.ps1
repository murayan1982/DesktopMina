$ErrorActionPreference = 'Stop'

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf) -or
    -not (Test-Path -LiteralPath (Join-Path $wpf 'PresentationFramework.dll') -PathType Leaf)) {
    throw 'The 64-bit .NET Framework 4.x C# compiler and WPF are required.'
}

$output = Join-Path $PSScriptRoot 'bin'
$assets = Join-Path $output 'assets'
New-Item -ItemType Directory -Force -Path $assets | Out-Null

$source = Join-Path $PSScriptRoot 'DesktopMina.cs'
$offlineDemo = Join-Path $PSScriptRoot 'OfflineDemo.cs'
$mascotPosition = Join-Path $PSScriptRoot 'MascotPosition.cs'
$startupShortcut = Join-Path $PSScriptRoot 'StartupShortcut.cs'
$chatWindow = Join-Path $PSScriptRoot 'ChatWindow.cs'
$frameworkChat = Join-Path $PSScriptRoot 'FrameworkChat.cs'
$replyPlayback = Join-Path $PSScriptRoot 'ReplyPlayback.cs'
$playbackVolumeSettings = Join-Path $PSScriptRoot 'PlaybackVolumeSettings.cs'
$volumeWindow = Join-Path $PSScriptRoot 'VolumeWindow.cs'
$chatHistory = Join-Path $PSScriptRoot 'ChatHistory.cs'
$backlog = Join-Path $PSScriptRoot 'BacklogWindow.cs'
$conversationStyle = Join-Path $PSScriptRoot 'ConversationStyle.cs'
$replyTextAnimation = Join-Path $PSScriptRoot 'ReplyTextAnimation.cs'
$executable = Join-Path $output 'DesktopMina.exe'
$compilerArguments = @(
    '/nologo'
    '/target:winexe'
    '/codepage:65001'
    '/optimize+'
    "/out:$executable"
    "/reference:$wpf\WindowsBase.dll"
    "/reference:$wpf\PresentationCore.dll"
    "/reference:$wpf\PresentationFramework.dll"
    "/reference:$framework\System.Xaml.dll"
    '/reference:System.Windows.Forms.dll'
    '/reference:System.Drawing.dll'
    '/reference:System.Runtime.Serialization.dll'
    (Join-Path $PSScriptRoot 'AssemblyInfo.cs')
    $source
    $offlineDemo
    $mascotPosition
    $startupShortcut
    $chatWindow
    $frameworkChat
    $replyPlayback
    $playbackVolumeSettings
    $volumeWindow
    $chatHistory
    $backlog
    $conversationStyle
    $replyTextAnimation
    (Join-Path $PSScriptRoot 'WaveRecording.cs')
    (Join-Path $PSScriptRoot 'SpeechDetector.cs')
    (Join-Path $PSScriptRoot 'HandsFreeCapture.cs')
    (Join-Path $PSScriptRoot 'VoiceTranscription.cs')
)
& $compiler @compilerArguments
if ($LASTEXITCODE -ne 0) {
    throw "DesktopMina build failed (exit code $LASTEXITCODE)."
}

foreach ($name in 'mina.png', 'mina_reaction.png', 'mina_thinking.png', 'mina_speaking.png', 'mina_blink.png') {
    $artwork = Join-Path (Join-Path $PSScriptRoot 'assets') $name
    $builtArtwork = Join-Path $assets $name
    if (Test-Path -LiteralPath $artwork -PathType Leaf) {
        Copy-Item -LiteralPath $artwork -Destination $builtArtwork -Force
    } elseif (Test-Path -LiteralPath $builtArtwork -PathType Leaf) {
        Remove-Item -LiteralPath $builtArtwork -Force
    }
}
