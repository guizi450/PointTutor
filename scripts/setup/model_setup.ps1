param([ValidateSet('en','zh')][string]$Language)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
Set-Location (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$p = Join-Path $env:LOCALAPPDATA 'PointTutor.OpenSource/language.txt'
$lang = if(Test-Path -LiteralPath $p){(Get-Content -LiteralPath $p -Raw).Trim()}else{(Get-Content -LiteralPath 'language.default' -Raw).Trim()}
if($Language){$lang=$Language}
$zh = $lang -eq 'zh'
function L($ch,$en){if($zh){$ch}else{$en}}
Write-Host (L '指尖课堂 · 可选本地模型安装' 'PointTutor · Optional local model setup')
Write-Host (L '仅用 API 和 Windows 系统语音无需下载模型。' 'API mode and Windows speech need no local models.')
Write-Host (L '1. Qwen3-VL 4B：本地看屏 + llama.cpp CUDA（约 4 GB 下载）' '1. Qwen3-VL 4B: local vision + llama.cpp CUDA (about 4 GB download)')
Write-Host (L '2. SenseVoiceSmall：麦克风语音识别和 Python 依赖（约 300 MB+）' '2. SenseVoiceSmall: microphone speech recognition and Python dependencies (about 300 MB+)')
Write-Host (L '3. 查看 Qwen 自然朗读安装说明（需要 NVIDIA GPU，较大下载）' '3. View Qwen natural speech setup instructions (NVIDIA GPU, large downloads)')
Write-Host (L '4. 查看全部模型下载链接和存放位置（不下载）' '4. Show all model download links and locations (no downloads)')
Write-Host (L '0. 退出' '0. Exit')
$choice=Read-Host (L '请选择' 'Choose')
if($choice -eq '0'){exit}
if($choice -eq '4'){
 Write-Host (L '本地看屏：Qwen3-VL 4B；需主模型和视觉编码器，放在 runtime/models/vision。' 'Local vision: Qwen3-VL 4B; place both GGUF weights in runtime/models/vision.')
 Write-Host 'https://modelscope.cn/models/Qwen/Qwen3-VL-4B-Instruct-GGUF'
 Write-Host 'https://huggingface.co/Qwen/Qwen3-VL-4B-Instruct-GGUF'
 Write-Host 'Qwen3VL-4B-Instruct-Q4_K_M.gguf + mmproj-Qwen3VL-4B-Instruct-Q8_0.gguf'
 Write-Host (L '需 llama.cpp CUDA 运行库，菜单 1 自动准备。' 'Requires llama.cpp CUDA runtime; option 1 prepares it.')
 Write-Host (L '语音识别：SenseVoiceSmall，菜单 2 自动安装，模型位置 runtime/models/asr。' 'Speech recognition: SenseVoiceSmall, option 2 installs it in runtime/models/asr.')
 Write-Host 'https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2025-09-09.tar.bz2'
 Write-Host (L '自然朗读：Qwen3-TTS 1.7B CustomVoice，模型位置 runtime/models/qwen-tts；需要独立 GPU 推理环境。' 'Natural narration: Qwen3-TTS 1.7B CustomVoice in runtime/models/qwen-tts; requires a separate GPU environment.')
 Write-Host 'https://huggingface.co/Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice'
 Write-Host (L '详细说明：https://github.com/guizi450/PointTutor/blob/main/README.zh.md' 'Full instructions: https://github.com/guizi450/PointTutor#3-configure-models')
 Read-Host (L '按 Enter 退出' 'Press Enter to exit') | Out-Null
 exit
}
if($choice -eq '3'){
 Write-Host (L 'https://github.com/guizi450/PointTutor/blob/main/README.zh.md' 'https://github.com/guizi450/PointTutor#3-configure-models')
 Write-Host 'https://huggingface.co/Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice'
 Write-Host (L '请按 README 安装 Qwen3-TTS 运行环境并下载权重。' 'Follow the README to install the Qwen3-TTS environment and download weights.')
 Read-Host (L '按 Enter 退出' 'Press Enter to exit') | Out-Null
 exit
}
if($choice -notin '1','2'){exit}
$python = $env:POINTTUTOR_PYTHON
if(!$python -or !(Test-Path -LiteralPath $python -PathType Leaf)){
 $cmd=Get-Command python.exe -ErrorAction SilentlyContinue | Where-Object {$_.Source -notmatch 'WindowsApps'} | Select-Object -First 1
 $python=$cmd.Source
}
if(!$python){
 Write-Host (L '请先安装 Python 3.13，安装时勾选加入 PATH：' 'Install Python 3.13 and select Add Python to PATH first:')
 Write-Host 'https://www.python.org/downloads/windows/'
 Read-Host (L '按 Enter 退出' 'Press Enter to exit') | Out-Null
 exit 1
}
if($choice -eq '1'){& $python scripts/setup/setup_local.py}else{& $python scripts/setup/setup_voice.py}
$rc=$LASTEXITCODE
if($rc -eq 0){Write-Host (L '完成。请重启指尖课堂。' 'Done. Restart PointTutor.')}else{Write-Host (L '下载失败，请检查网络并重试。' 'Setup failed. Check connectivity and retry.')}
Read-Host (L '按 Enter 退出' 'Press Enter to exit') | Out-Null
exit $rc
