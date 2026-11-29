# Δημιουργεί νέο GitHub Release με το Pharmacy.exe, ώστε τα PC του φαρμακείου να το βρουν
# μέσω του AutoUpdater.
#
# Χρήση (από τον φάκελο του project):
#   powershell -ExecutionPolicy Bypass -File tools\Publish-Release.ps1 -Notes "Τι άλλαξε"
#
# Προϋποθέσεις: git push έχει γίνει, και το GitHub CLI είναι συνδεδεμένο (gh auth login).
#
# Σημείωση για την έκδοση: το post-build script αυξάνει την έκδοση στο GlobalVariables.vb
# ΜΕΤΑ το compile. Άρα το exe έχει την έκδοση που γράφει το αρχείο ΠΡΙΝ το build· αυτήν
# διαβάζουμε και χρησιμοποιούμε ως tag του Release.

param(
  [string]$Notes = "",
  [string]$Configuration = "Debug"
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root

# 0) Έλεγχοι
gh auth status *> $null
if ($LASTEXITCODE -ne 0) { throw "Το GitHub CLI δεν είναι συνδεδεμένο. Τρέξε: gh auth login" }

if (git status --porcelain) {
  throw "Υπάρχουν αλλαγές χωρίς commit. Κάνε πρώτα commit και push."
}
git fetch --quiet
if ((git rev-parse HEAD) -ne (git rev-parse '@{u}')) {
  throw "Το local branch δεν είναι ίδιο με το GitHub. Κάνε πρώτα push."
}

# 1) Έκδοση που θα μπει στο exe
$gv = Get-Content -LiteralPath (Join-Path $root 'GlobalVariables.vb') -Raw -Encoding UTF8
$m = [regex]::Match($gv, '(?im)Version\s+As\s+String\s*=\s*"(?<v>v?\d+\.\d+\.\d+)"')
if (-not $m.Success) { throw "Δεν βρέθηκε η έκδοση στο GlobalVariables.vb" }
$version = $m.Groups['v'].Value
if (-not $version.StartsWith('v')) { $version = "v$version" }
Write-Host "Έκδοση release: $version" -ForegroundColor Cyan

# 2) Build
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
$proj = (Get-ChildItem -LiteralPath $root -Filter *.vbproj | Select-Object -First 1).FullName
& $msbuild $proj /t:Rebuild /p:Configuration=$Configuration /v:m /nologo
if ($LASTEXITCODE -ne 0) { throw "Το build απέτυχε" }

$exe = Join-Path $root "bin\$Configuration\Pharmacy.exe"
if (-not (Test-Path -LiteralPath $exe)) { throw "Δεν βρέθηκε το $exe" }

# 3) Release στο GitHub
if (-not $Notes) { $Notes = "Έκδοση $version" }
gh release create $version $exe --title $version --notes $Notes --target (git rev-parse HEAD)
if ($LASTEXITCODE -ne 0) { throw "Η δημιουργία του Release απέτυχε" }

# 4) Το build αύξησε την έκδοση στο GlobalVariables.vb → commit & push
git add GlobalVariables.vb
git commit -m "Έκδοση μετά το release $version" | Out-Null
git push --quiet

Write-Host "✅ Το Release $version δημοσιεύτηκε. Τα PC θα το βρουν στο επόμενο άνοιγμα του προγράμματος." -ForegroundColor Green
