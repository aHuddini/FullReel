# Ships a FullReel release from dev. Run it only after the owner has approved the version's manifest entry.
# (Ported from UniPlaySong's release.ps1.)
#
#   powershell -ExecutionPolicy Bypass -File scripts/release.ps1 -DryRun   # checks + build only, nothing leaves the PC
#   powershell -ExecutionPolicy Bypass -File scripts/release.ps1           # the real release
#
# Every check runs before anything is pushed. main goes last: Playnite reads the manifest from there, so the .pext
# must be downloadable first. Nothing is rolled back after a push: the script stops and says what is live.
param([switch]$DryRun)
$ErrorActionPreference = 'Continue'   # native tools write progress to stderr; exit codes are checked instead

$Repo = 'aHuddini/FullReel'
$Manifest = 'Manifest/installer.yaml'
$Toolbox = 'C:\Projects\UniPSound\Playnite-master\source\Tools\Playnite.Toolbox\bin\x86\Release\toolbox.exe'
if (-not (Test-Path $Toolbox)) { $Toolbox = "$env:LOCALAPPDATA\Playnite\Toolbox.exe" }
$MaxNotesWords = 300                  # house rule for the GitHub release body
$VerifyAttempts = 3                   # the asset can take a few seconds to be served after upload
$VerifyWaitSeconds = 10

$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

function Fail([string]$message) { Write-Host "STOP: $message" -ForegroundColor Red; exit 1 }
function Step([string]$message) { Write-Host "`n== $message" -ForegroundColor Cyan }
function Run([string]$exe, [string[]]$arguments, [string]$state = '') {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { Fail "$exe $($arguments -join ' ') exited $LASTEXITCODE. $state" }
}

# ---------------------------------------------------------------- pre-flight
Step 'Pre-flight'
$version = (Get-Content version.txt -Raw).Trim()
$today = Get-Date -Format 'yyyy-MM-dd'
$asset = "FullReel-$($version -replace '\.', '_').pext"
$pext = Join-Path $root "pext\$asset"
$notes = Join-Path $root "docs\release_notes\$version.md"

$branch = (git rev-parse --abbrev-ref HEAD).Trim()
if ($branch -ne 'dev') { Fail "on '$branch', not dev" }
if (git status --porcelain --untracked-files=no) { Fail 'uncommitted changes; commit them first' }

$extensionVersion = (Select-String -Path extension.yaml -Pattern '^Version:\s*(\S+)').Matches[0].Groups[1].Value
if ($extensionVersion -ne $version) { Fail "extension.yaml says $extensionVersion, version.txt says $version" }

# Parsing catches an un-doubled apostrophe, which Playnite's add-on browser would otherwise hit after publishing
$parse = @'
import sys, yaml
p = yaml.safe_load(open(sys.argv[1], encoding='utf-8-sig'))['Packages'][0]
print(p['Version'], p['ReleaseDate'], p['PackageUrl'], len(p['Changelog'] or []), sep='|')
'@
$top = python -c $parse $Manifest
if ($LASTEXITCODE -ne 0) { Fail "$Manifest does not parse (an apostrophe not doubled?)" }
$manifestVersion, $manifestDate, $manifestUrl, $manifestItems = $top.Trim() -split '\|'
$expectedUrl = "https://github.com/$Repo/releases/download/$version/$asset"
if ($manifestVersion -ne $version) { Fail "top manifest entry is $manifestVersion, not $version" }
if ($manifestDate -ne $today) { Fail "manifest ReleaseDate is $manifestDate, not today ($today)" }
if ($manifestUrl -ne $expectedUrl) { Fail "manifest PackageUrl is $manifestUrl, expected $expectedUrl" }
if ([int]$manifestItems -lt 1) { Fail 'manifest entry has no changelog items' }

if (-not (Select-String -Path CHANGELOG.md -SimpleMatch "## [$version] - $today" -Quiet)) {
    Fail "CHANGELOG.md has no '## [$version] - $today' section"
}
if (-not (Select-String -Path README.md -SimpleMatch "What's New - v$version" -Quiet)) {
    Fail "README.md has no `"What's New - v$version`" section"
}

if (-not (Test-Path $notes)) { Fail "no release notes at $notes" }
# Link targets, bullets and '##' aren't words
$words = @((Get-Content $notes -Raw) -replace '\(https?://[^)]*\)', '' -split '\s+' | Where-Object { $_ -match '\w' }).Count
if ($words -gt $MaxNotesWords) { Fail "release notes are $words words; the limit is $MaxNotesWords" }

if (-not (Test-Path $Toolbox)) { Fail "toolbox not found at $Toolbox" }
Run gh @('auth', 'status')
git rev-parse -q --verify "refs/tags/$version" | Out-Null
if ($LASTEXITCODE -eq 0) { Fail "tag $version already exists locally" }
Run git @('fetch', 'origin')
$remoteTag = git ls-remote --tags origin "refs/tags/$version"
if ($LASTEXITCODE -ne 0) { Fail 'could not read tags from origin' }
if ($remoteTag) { Fail "tag $version already exists on origin" }
gh release view $version --repo $Repo 2>$null | Out-Null
if ($LASTEXITCODE -eq 0) { Fail "a GitHub release $version already exists" }
Write-Host "OK: $version, $manifestItems manifest items, notes $words words"

# ---------------------------------------------------------------- merge main back in (real run only)
if (-not $DryRun) {
    Step 'Merge origin/main into dev'
    $before = (git rev-parse HEAD).Trim()
    git merge origin/main --no-edit
    if ($LASTEXITCODE -ne 0) {
        $conflicts = @(git diff --name-only --diff-filter=U)
        if ($conflicts.Count -ne 1 -or $conflicts[0] -ne $Manifest) {
            git merge --abort
            Fail "merge conflicts beyond the manifest: $($conflicts -join ', ')"
        }
        Run git @('checkout', $before, '--', $Manifest)
        Run git @('commit', '--no-edit')
    }
    # A clean merge can still drop dev's entry (main had it stripped). The approved manifest always wins.
    git diff --quiet $before HEAD -- $Manifest
    if ($LASTEXITCODE -ne 0) {
        Run git @('checkout', $before, '--', $Manifest)
        Run git @('commit', '-m', 'docs(manifest): keep the approved entry after merging main', '-m', 'Co-Authored-By: Claude')
    }
}

# ---------------------------------------------------------------- build
Step 'Clean, build, test, package'
Run dotnet @('clean', '-c', 'Release', '-v', 'q')
Run dotnet @('build', '-c', 'Release', '-v', 'q')
Run dotnet @('test', 'tests/FullVid.Tests.csproj', '-c', 'Release')
Run powershell @('-ExecutionPolicy', 'Bypass', '-File', 'scripts/package_extension.ps1')
if (-not (Test-Path $pext)) { Fail "package not found at $pext" }
if (git status --porcelain --untracked-files=no) { Fail 'the build changed tracked files; commit or fix them first' }

if ($DryRun) {
    Write-Host "`nDRY RUN passed. Nothing was merged, pushed, tagged or published. Package: $pext" -ForegroundColor Green
    exit 0
}

# ---------------------------------------------------------------- ship
Step 'Fast-forward main, tag, push dev and the tag'
Run git @('fetch', '.', 'dev:main')                     # fast-forward only: refuses if main has diverged
Run git @('tag', $version)
Run git @('push', '--atomic', 'origin', 'dev', "refs/tags/$version") "Nothing is live. Delete the local tag $version before a re-run."

Step 'Publish GitHub release'
Run gh @('release', 'create', $version, $pext, '--repo', $Repo, '--title', "FullReel $version",
         '--notes-file', $notes, '--verify-tag', '--latest') "dev and tag $version are pushed; main is not, so Playnite users see nothing yet."

Step 'Push main (Playnite starts offering the update)'
Run git @('push', 'origin', 'main') "The GitHub release is LIVE, but main is not pushed, so Playnite does not offer it yet."

# ---------------------------------------------------------------- verify
Step 'Toolbox verify'
for ($attempt = 1; $attempt -le $VerifyAttempts; $attempt++) {
    & $Toolbox verify Installer (Join-Path $root $Manifest)
    $installerOk = $LASTEXITCODE -eq 0
    & $Toolbox verify Addon (Join-Path $root 'Manifest\Huddini_FullReel.yaml')
    if ($installerOk -and $LASTEXITCODE -eq 0) {
        Write-Host "`nRELEASED $version and verified: https://github.com/$Repo/releases/tag/$version" -ForegroundColor Green
        exit 0
    }
    if ($attempt -lt $VerifyAttempts) { Start-Sleep -Seconds $VerifyWaitSeconds }
}
Fail "release $version is LIVE but toolbox verify failed $VerifyAttempts times; check the asset and manifest by hand"
