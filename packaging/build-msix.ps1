param(
    # Các giá trị mặc định lấy từ Partner Center > Khóa Riêng (9N17D8P7SFGQ) > Product identity.
    [string]$IdentityName = "Mrth.KhaRing",
    [string]$Publisher = "CN=FE3EC079-E35B-4A92-B21B-9E08D419AD96",
    [string]$PublisherDisplayName = "Mr thể",
    [string]$Version = "1.3.0.0",
    [string]$Runtime = "win-x64",
    [switch]$SelfContained = $true,
    [switch]$Sign,
    [string]$CertPassword = "KhoaRieng-Dev-2026"
)

# Đóng gói Khóa Riêng thành MSIX để nộp Microsoft Store.
# Publisher phải trùng đúng "Publisher" mà Partner Center cấp cho app của bạn.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$appProject = Join-Path $root '..\LockWin\LockWin.csproj'
$staging = Join-Path $root 'obj\staging'
$outDir = Join-Path $root 'out'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

# 1) Tìm makeappx/signtool trong gói Microsoft.Windows.SDK.BuildTools (NuGet).
$tools = Get-ChildItem (Join-Path $env:USERPROFILE '.nuget\packages\microsoft.windows.sdk.buildtools') -Recurse -Filter makeappx.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1
if (-not $tools) {
    throw "Không tìm thấy makeappx.exe. Chạy: dotnet restore packaging\tools.csproj"
}
$makeappx = $tools.FullName
$signtoolDir = Split-Path $makeappx -Parent
$signtool = Join-Path $signtoolDir 'signtool.exe'

if (Get-Process KhoaRieng -ErrorAction SilentlyContinue) {
    throw "Khóa Riêng đang chạy. Hãy thoát ứng dụng rồi chạy lại script."
}

# 2) Publish ứng dụng.
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Force -Path $staging | Out-Null
$publishDir = Join-Path $staging 'app'
$selfArg = if ($SelfContained) { 'true' } else { 'false' }
Write-Host "Publishing $appProject ..."
dotnet publish $appProject -c Release -r $Runtime --self-contained $selfArg `
    -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false `
    -o $publishDir -v q
if ($LASTEXITCODE -ne 0) { throw "dotnet publish thất bại." }

# 3) Chuẩn bị nội dung gói.
$stageRoot = Join-Path $staging 'package'
New-Item -ItemType Directory -Force -Path $stageRoot | Out-Null
Copy-Item (Join-Path $publishDir '*') $stageRoot -Recurse -Force
Copy-Item (Join-Path $root 'Assets') $stageRoot -Recurse -Force
$manifestPath = Join-Path $stageRoot 'AppxManifest.xml'
[IO.File]::WriteAllText($manifestPath, [IO.File]::ReadAllText((Join-Path $root 'Package.appxmanifest')), (New-Object System.Text.UTF8Encoding($false)))
$xml = New-Object System.Xml.XmlDocument
$xml.PreserveWhitespace = $true
$xml.Load($manifestPath)
$identity = $xml.SelectSingleNode('/*[local-name()="Package"]/*[local-name()="Identity"]')
$identity.SetAttribute('Name', $IdentityName)
$identity.SetAttribute('Publisher', $Publisher)
$identity.SetAttribute('Version', $Version)
$pubDisplay = $xml.SelectSingleNode('/*[local-name()="Package"]/*[local-name()="Properties"]/*[local-name()="PublisherDisplayName"]')
if ($pubDisplay) { $pubDisplay.InnerText = $PublisherDisplayName }
$xml.Save($manifestPath)

# 4) Đóng gói MSIX.
$msix = Join-Path $outDir ("KhoaRieng_{0}_{1}.msix" -f $Version, $Runtime)
if (Test-Path $msix) { Remove-Item $msix -Force }
Write-Host "Packing $msix ..."
& $makeappx pack /d $stageRoot /p $msix /o
if ($LASTEXITCODE -ne 0) { throw "makeappx pack thất bại." }

# 5) Ký (tùy chọn) bằng chứng chỉ tự tạo để cài thử trên máy.
if ($Sign) {
    $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $Publisher -and $_.HasPrivateKey } | Select-Object -First 1
    if (-not $cert) {
        Write-Host "Tạo chứng chỉ tự ký $Publisher ..."
        $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $Publisher `
            -CertStoreLocation Cert:\CurrentUser\My -KeyUsage DigitalSignature `
            -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3')
    }
    $pfx = Join-Path $staging 'sign.pfx'
    $secure = ConvertTo-SecureString -String $CertPassword -Force -AsPlainText
    Export-PfxCertificate -Cert $cert -FilePath $pfx -Password $secure | Out-Null
    & $signtool sign /fd SHA256 /f $pfx /p $CertPassword $msix
    if ($LASTEXITCODE -ne 0) { throw "signtool sign thất bại." }
    Write-Host "Đã ký bằng chứng chỉ tự ký (chỉ để cài thử, Store sẽ ký lại)."
}

Write-Host ""
Write-Host "Xong: $msix"
