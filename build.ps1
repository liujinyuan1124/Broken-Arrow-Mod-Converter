# 编译 BA_mod_converter.exe（依赖系统自带的 .NET Framework 4.8 csc）
$csc = "C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
if (-not (Test-Path $csc)) { Write-Error "找不到 csc.exe，请确认已安装 .NET Framework 4.8"; exit 1 }
New-Item -ItemType Directory -Force bin | Out-Null
& $csc /nologo /utf8output /target:exe /out:bin/BA_mod_converter.exe json.cs engine.cs gui.cs
if ($LASTEXITCODE -eq 0) { Write-Host "OK -> bin/BA_mod_converter.exe" }
# 可选：自签（需先有代码签名证书）
# Set-AuthenticodeSignature bin/BA_mod_converter.exe (Get-ChildItem Cert:/CurrentUser/My | Where Subject -eq "CN=...")
