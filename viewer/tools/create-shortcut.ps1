# デスクトップに「kintone 調査結果ビューアー」のショートカットを作る（Release ビルドの EXE を指す）。
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'src\KintoneGuideViewer.App\bin\Release\net10.0-windows\KintoneGuideViewer.App.exe'
if (-not (Test-Path $exe)) {
    Write-Host "先に dotnet build KintoneGuideViewer.slnx -c Release を実行してください。($exe)"
    exit 1
}
$desktop = [Environment]::GetFolderPath('Desktop')
$lnk = Join-Path $desktop 'kintone 調査結果ビューアー.lnk'
$shell = New-Object -ComObject WScript.Shell
$sc = $shell.CreateShortcut($lnk)
$sc.TargetPath = $exe
$sc.WorkingDirectory = Split-Path -Parent $exe
$sc.Description = 'kintone 総合調査報告書（開発・API連携・管理・AI）を確認するビューアー'
$sc.IconLocation = "$exe,0"
$sc.Save()
Write-Host "作成しました: $lnk"
