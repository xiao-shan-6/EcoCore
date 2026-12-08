param(
    [string]$Voice = "zh-CN-YunxiNeural",
    [string]$Rate = "+38%",
    [string]$Pitch = "-2Hz",
    [string]$Out = "dist\EcoCore-intro-v2-1080p.mp4"
)
$ErrorActionPreference = "Stop"
$root = "C:\deepseek\笔记本电源优化"
$bin = "$root\tools\ff\ffmpeg-9.1-essentials_build\bin"
$ff = "$bin\ffmpeg.exe"
$py = "C:\Users\xiaoshan\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe"
$env:PYTHONPATH = "$root\video\pylibs"
Set-Location "$root\video"
New-Item -ItemType Directory -Force build2, tts2, ..\dist | Out-Null

# ── 1. 画面 ───────────────────────────────────────────────
& $py gen_frames2.py | Out-Host

# ── 2. 神经网络配音（edge-tts）────────────────────────────
$seg = Get-Content segments2.json -Raw -Encoding UTF8 | ConvertFrom-Json
$durs = @{}
foreach ($s in $seg) {
    $mp3 = "tts2\$($s.id).mp3"
    $wav = "tts2\$($s.id).wav"
    & $py "$root\video\tts.py" $Voice $Rate $Pitch $s.narration $mp3 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "配音失败 $($s.id)" }
    & $ff -y -hide_banner -loglevel error -i $mp3 -ar 48000 -ac 1 -c:a pcm_s16le $wav
    $d = (& "$bin\ffprobe.exe" -v error -show_entries format=duration -of csv=p=0 $wav).Trim()
    $durs[$s.id] = [math]::Round([double]$d, 2)
    "  配音 $($s.id): $($durs[$s.id]) s"
}

# ── 3. 转场音效（自己合成，不依赖曲库）──────────────────
if (-not (Test-Path build2\whoosh.wav)) {
    & $ff -y -hide_banner -loglevel error -f lavfi -i "anoisesrc=d=0.28:c=pink:a=0.5" `
        -af "highpass=f=900,lowpass=f=6500,afade=t=in:st=0:d=0.02,afade=t=out:st=0.12:d=0.16,volume=0.30" `
        -ar 48000 -ac 1 build2\whoosh.wav
}
if (-not (Test-Path build2\thump.wav)) {
    & $ff -y -hide_banner -loglevel error -f lavfi -i "sine=frequency=90:duration=0.22" `
        -af "afade=t=out:st=0.02:d=0.20,volume=0.55" -ar 48000 -ac 1 build2\thump.wav
}

# ── 4. 每段：图 + 配音（硬切，只用 0.10 s 过渡）+ 段首音效 ─
$fps = 30
$padHead = 0.12
$padTail = 0.22
$list = @()
$srt = @()
$tSum = 0.0
$n = 1

foreach ($s in $seg) {
    $d = [math]::Round($durs[$s.id] + $padHead + $padTail, 2)
    $segMp4 = "build2\$($s.id).mp4"

    # 段首 0.18 s 静音 + 配音 + 0.34 s 尾巴
    & $ff -y -hide_banner -loglevel error -i "tts2\$($s.id).wav" `
        -af "adelay=180:all=1,apad=whole_dur=$d" -ar 48000 -ac 1 "build2\$($s.id)-a.wav"

    $fadeOut = [math]::Round($d - 0.22, 2)
    $vf = "scale=2688:1512,zoompan=z='min(1+0.00030*on,1.055)':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d=1:s=1920x1080:fps=$fps,fade=t=in:st=0:d=0.10,fade=t=out:st=$($fadeOut):d=0.20,format=yuv420p"

    # 音效：偶数段 whoosh，奇数段 whoosh+thump
    if ($n % 2 -eq 1) {
        & $ff -y -hide_banner -loglevel error -loop 1 -i "frames2\$($s.id).png" -i "build2\$($s.id)-a.wav" -i build2\whoosh.wav -i build2\thump.wav `
            -filter_complex "[0:v]$vf[v];[2:a]volume=1.0[w];[1:a][w]amix=inputs=2:duration=first:normalize=0[a]" `
            -map "[v]" -map "[a]" -t $d -c:v libx264 -preset medium -crf 20 -c:a aac -b:a 160k -ar 48000 -ac 1 $segMp4
    } else {
        & $ff -y -hide_banner -loglevel error -loop 1 -i "frames2\$($s.id).png" -i "build2\$($s.id)-a.wav" -i build2\whoosh.wav `
            -filter_complex "[0:v]$vf[v];[2:a]volume=1.0[w];[1:a][w]amix=inputs=2:duration=first:normalize=0[a]" `
            -map "[v]" -map "[a]" -t $d -c:v libx264 -preset medium -crf 20 -c:a aac -b:a 160k -ar 48000 -ac 1 $segMp4
    }
    if ($LASTEXITCODE -ne 0) { throw "分段渲染失败 $($s.id)" }

    $list += "file '$($s.id).mp4'"
    $st = $tSum
    $en = $tSum + $d
    $srt += "$n`r`n{0:00}:{1:00}:{2:00},{3:000} --> {4:00}:{5:00}:{6:00},{7:000}`r`n$($s.caption)`r`n" -f `
        [int][math]::Floor($st / 3600), [int][math]::Floor(($st % 3600) / 60), [int][math]::Floor($st % 60), [int](($st - [math]::Floor($st)) * 1000),
        [int][math]::Floor($en / 3600), [int][math]::Floor(($en % 3600) / 60), [int][math]::Floor($en % 60), [int](($en - [math]::Floor($en)) * 1000)
    $tSum = $en
    $n++
}

$list | Set-Content build2\list.txt -Encoding ascii
$srt -join "`r`n" | Set-Content "..\$($Out -replace '\.mp4$', '.srt')" -Encoding UTF8

& $ff -y -hide_banner -loglevel error -f concat -safe 0 -i build2\list.txt -c copy "..\$Out"
if ($LASTEXITCODE -ne 0) { throw "拼接失败" }

$f = Get-Item "..\$Out"
"总时长 $([math]::Round($tSum,2)) 秒"
"{0}  {1:N2} MB" -f $f.Name, ($f.Length / 1MB)
"SHA256 " + (Get-FileHash $f.FullName -Algorithm SHA256).Hash
