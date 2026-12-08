param(
    [string]$Ffmpeg = "C:\deepseek\笔记本电源优化\tools\ff\ffmpeg-9.1-essentials_build\bin\ffmpeg.exe",
    [string]$Out = "dist\EcoCore-intro-1080p.mp4"
)
$ErrorActionPreference = "Stop"
Set-Location "C:\deepseek\笔记本电源优化\video"
New-Item -ItemType Directory -Force build, ..\dist | Out-Null

$seg = Get-Content segments.json -Raw -Encoding UTF8 | ConvertFrom-Json
$durs = @{}
(Get-Content durations.json -Raw -Encoding UTF8 | ConvertFrom-Json) | ForEach-Object { $durs[$_.id] = [double]$_.dur }

$fps = 30
$pad = 0.55
$list = @()
$srt = @()
$t = 0.0
$n = 1

foreach ($s in $seg) {
    $d = [math]::Round($durs[$s.id] + $pad, 2)
    $padWav = "build\$($s.id)pad.wav"
    $segMp4 = "build\$($s.id).mp4"

    & $Ffmpeg -y -hide_banner -loglevel error -i "audio\$($s.id).wav" -af "apad=whole_dur=$d" -ar 48000 -ac 1 $padWav
    if ($LASTEXITCODE -ne 0) { throw "音频补齐失败 $($s.id)" }

    $fadeOut = [math]::Round($d - 0.4, 2)
    $vf = "scale=2688:1512,zoompan=z='min(1+0.00015*on,1.03)':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d=1:s=1920x1080:fps=$fps,fade=t=in:st=0:d=0.35,fade=t=out:st=$($fadeOut):d=0.4,format=yuv420p"
    & $Ffmpeg -y -hide_banner -loglevel error -loop 1 -i "frames\$($s.id).png" -i $padWav `
        -filter_complex "[0:v]$vf[v]" -map "[v]" -map 1:a -t $d `
        -c:v libx264 -preset medium -crf 20 -profile:v high -c:a aac -b:a 160k -ar 48000 -ac 1 -shortest $segMp4
    if ($LASTEXITCODE -ne 0) { throw "分段渲染失败 $($s.id)" }

    $list += "file '$($s.id).mp4'"

    $start = $t
    $end = $t + $d
    $srt += "$n`r`n{0:00}:{1:00}:{2:00},{3:000} --> {4:00}:{5:00}:{6:00},{7:000}`r`n$($s.caption)`r`n" -f `
        [int][math]::Floor($start/3600), [int][math]::Floor(($start%3600)/60), [int][math]::Floor($start%60), [int](($start - [math]::Floor($start)) * 1000),
        [int][math]::Floor($end/3600), [int][math]::Floor(($end%3600)/60), [int][math]::Floor($end%60), [int](($end - [math]::Floor($end)) * 1000)
    $t = $end
    $n++
    "  段 $($s.id): $d 秒（旁白 $($durs[$s.id]) s）"
}

$list | Set-Content build\list.txt -Encoding ascii
$srt -join "`r`n" | Set-Content "..\$($Out -replace '\.mp4$', '.srt')" -Encoding UTF8

& $Ffmpeg -y -hide_banner -loglevel error -f concat -safe 0 -i build\list.txt -c copy "..\$Out"
if ($LASTEXITCODE -ne 0) { throw "拼接失败" }

"总时长 $([math]::Round($t,2)) 秒"
$f = Get-Item "..\$Out"
"{0}  {1:N2} MB" -f $f.Name, ($f.Length / 1MB)
"SHA256 " + (Get-FileHash $f.FullName -Algorithm SHA256).Hash
