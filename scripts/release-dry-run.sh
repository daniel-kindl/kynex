#!/usr/bin/env bash
# Run the prepare and sign jobs of the one-button release.yml locally with
# throwaway keys. It runs the same release tool, apksigner, aapt2, jq and openssl
# commands, in the same order and with the same arguments as a dry run of the
# workflow:
# - prepare: the release tool "prepare" on copies of the Android project and the
#   changelog, and "next" for the first release.
# - sign: sign the APK, write the manifest source, canonicalize it with jq, write
#   the ledger from release/revocations.json, sign the manifest and the ledger
#   with "openssl pkeyutl -sign -rawin", write the ledger envelope, and run
#   "check" on the four assets with the notes from "prepare".
# Then it checks that a second release gets sequence 2 for the manifest and for
# the ledger (--previous), refuses bad assets and bad signatures, and makes and
# restores an encrypted backup of the signing key with gpg.
# It does not run the build job (give it the APK), the push step or the release
# job. It uses no production key and no network, and it writes only into the
# work folder. It deletes the throwaway private keys at the end.
# Usage: scripts/release-dry-run.sh <release APK> [work folder]
#   The APK must have the version that "prepare" gives on the current commit.
#   Before the first release, that is version 0.2.0, code 200:
#   dotnet build src/Kynex.Android/Kynex.Android.csproj --configuration Release \
#     -p:ApplicationVersion=200 -p:ApplicationDisplayVersion=0.2.0
# Needs: the Android build tools (ANDROID_HOME), keytool, jq, gpg, git, openssl 3
# or later, and a Release build of tools/Kynex.ReleaseTool. Set OPENSSL_COMMAND
# to run another openssl binary. Set BUMP to auto, patch, minor or major (default
# auto), as the workflow input.
set -euo pipefail
if [[ $# -lt 1 || $# -gt 2 ]]; then
  echo "Usage: scripts/release-dry-run.sh <release APK> [work folder]" >&2
  exit 2
fi
REPO=$(cd "$(dirname "$0")/.." && pwd)
SOURCE_APK=$(realpath "$1")
D=$(realpath -m "${2:-$(mktemp -d)}")
BUMP=${BUMP:-auto}
mkdir -p "$D/meta" "$D/unsigned" "$D/assets" "$D/metadata" "$D/second" "$D/negative"
trap 'rm -rf "$D/test.keystore" "$D/restored.keystore" "$D/kynex-release.keystore" "$D/metadata.key" "$D/other.key" "$D/passphrase.txt" "$D/gnupg" "$D/test.keystore.gpg" "$D"/metadata-key.*' EXIT
# OPENSSL_COMMAND is split into words on purpose, so it can hold a loader and its options.
openssl() { ${OPENSSL_COMMAND:-command openssl} "$@"; }
tool() { dotnet run --project "$REPO/tools/Kynex.ReleaseTool" --configuration Release --no-build -- "$@"; }
# Runs a command that must refuse (exit code 1) with the named problem. Anything else stops the dry run.
refuse() {
  local label=$1 expected=$2 status=0 output
  shift 2
  output=$("$@") || status=$?
  printf '%s\n' "$output"
  if [[ $status -ne 1 ]]; then
    echo "FAIL: expected a refusal (exit 1) for: $label, got exit $status" >&2
    exit 1
  fi
  if ! grep -qx "problem: $expected" <<< "$output"; then
    echo "FAIL: expected the problem $expected for: $label" >&2
    exit 1
  fi
  echo "refused: $label"
}
echo "Work folder: $D"
tools=$(ls -d "$ANDROID_HOME"/build-tools/* | sort -V | tail -1)
cd "$D"; umask 077
cp "$SOURCE_APK" unsigned/dev.danielkindl.kynex-Signed.apk

echo "== 1. Throwaway keys (they stand in for the secrets and the dry-run pins)"
keytool -genkeypair -keystore test.keystore -storetype PKCS12 -storepass dryrun-store -keypass dryrun-store \
  -alias kynex -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=Kynex Dry Run, O=Synthetic" > /dev/null 2>&1
KEYSTORE_BASE64=$(base64 -w0 test.keystore)
CERT=$(keytool -list -v -keystore test.keystore -storepass dryrun-store -alias kynex | sed -n 's/^\s*SHA256: //p' | tr -d ':' | tr 'A-F' 'a-f')
openssl genpkey -algorithm ed25519 -out metadata.key
METADATA_KEY=$(cat metadata.key)
PUBLIC_KEY=$(openssl pkey -in metadata.key -pubout -outform DER | tail -c 32 | base64)
# The pins of a dry run, as the repository variables give them.
pins=(--public-key "$PUBLIC_KEY" --certificate "$CERT")
echo "openssl: $(openssl version)"

echo "== 2. prepare: the version, the changelog and the notes"
# The tool reads the git history of the repository, and writes only the copies in the work folder.
cp "$REPO/src/Kynex.Android/Kynex.Android.csproj" "$REPO/CHANGELOG.md" meta/
(cd "$REPO" && tool prepare --csproj "$D/meta/Kynex.Android.csproj" --changelog "$D/meta/CHANGELOG.md" --bump "$BUMP" \
  --notes "$D/meta/release-notes.md" --version-file "$D/meta/version.txt") | tee prepare.txt
VERSION=$(sed -n 's/^version=//p' prepare.txt)
VERSION_CODE=$(sed -n 's/^version_code=//p' prepare.txt)
"$tools/aapt2" dump badging unsigned/dev.danielkindl.kynex-Signed.apk > unsigned-badging.txt
if ! grep -q "^package: name='dev.danielkindl.kynex' versionCode='$VERSION_CODE' versionName='$VERSION'" unsigned-badging.txt; then
  echo "FAIL: the APK is not version $VERSION, code $VERSION_CODE, as prepare gives. Build it with that version." >&2
  exit 1
fi
echo "notes: $(wc -l < meta/release-notes.md) lines, changelog has ## $VERSION: $(grep -c "^## $VERSION\$" meta/CHANGELOG.md)"

echo "== 3. prepare: check the version against the last release (a dry run has none)"
tool next --version "$VERSION" --version-code "$VERSION_CODE" "${pins[@]}" | tee next.txt
SEQUENCE=$(sed -n 's/^sequence=//p' next.txt)

echo "== 4. sign: sign the APK"
KEYSTORE_PASSWORD=dryrun-store KEY_PASSWORD=dryrun-store KEY_ALIAS=kynex
export KEYSTORE_PASSWORD KEY_PASSWORD
keystore="$D/kynex-release.keystore"
printf '%s' "$KEYSTORE_BASE64" | base64 --decode > "$keystore"
"$tools/apksigner" sign --ks "$keystore" --ks-key-alias "$KEY_ALIAS" \
  --ks-pass env:KEYSTORE_PASSWORD --key-pass env:KEY_PASSWORD --v4-signing-enabled false \
  --out "assets/kynex-$VERSION.apk" unsigned/dev.danielkindl.kynex-Signed.apk
rm -f "$keystore"

echo "== 5. sign: read the APK facts"
apk="$D/assets/kynex-$VERSION.apk"
"$tools/apksigner" verify --print-certs "$apk" > signers.txt
"$tools/aapt2" dump badging "$apk" > badging.txt
echo "signers: $(grep -c 'certificate SHA-256 digest' signers.txt), debug signer gone: $(grep -c 'Android Debug' signers.txt || true)"
grep -q "certificate SHA-256 digest: $CERT" signers.txt
echo "APK certificate is the pinned test certificate: yes"
grep -E "^package:|^minSdk|^native-code" badging.txt | cut -c1-90

echo "== 6. sign: write the manifest source and the ledger"
tool manifest --apk "$apk" --badging badging.txt --signers signers.txt \
  --version "$VERSION" --version-code "$VERSION_CODE" --sequence "$SEQUENCE" \
  --out metadata/manifest-source.json "${pins[@]}"
jq -cSj . metadata/manifest-source.json > assets/kynex-manifest.json
echo "manifest source is already canonical: $(cmp -s assets/kynex-manifest.json metadata/manifest-source.json && echo yes || echo no)"
# A dry run starts the ledger at sequence 1, as release.yml does.
tool ledger --revocations "$REPO/release/revocations.json" --out metadata/ledger.json "${pins[@]}"

echo "== 7. sign: sign the manifest and the ledger"
key=$(mktemp "$D/metadata-key.XXXXXX")
chmod 600 "$key"
printf '%s\n' "$METADATA_KEY" > "$key"
openssl pkeyutl -sign -inkey "$key" -rawin \
  -in assets/kynex-manifest.json -out assets/kynex-manifest.json.sig
openssl pkeyutl -sign -inkey "$key" -rawin \
  -in metadata/ledger.json -out metadata/ledger.sig
rm -f "$key"
test "$(wc -c < assets/kynex-manifest.json.sig)" -eq 64
test "$(wc -c < metadata/ledger.sig)" -eq 64
echo "signatures: 64 bytes each"

echo "== 8. sign: write the ledger envelope and check the release"
tool envelope --ledger metadata/ledger.json --signature metadata/ledger.sig \
  --out assets/kynex-revocations.json "${pins[@]}"
tool check --folder assets --tag "v$VERSION" --notes meta/release-notes.md \
  --badging badging.txt --signers signers.txt "${pins[@]}"
ls assets

echo "== 9. The next release: sequence 2 from the signed manifest and ledger"
tool next --version 0.3.0 --version-code 300 --previous-manifest assets/kynex-manifest.json \
  --previous-signature assets/kynex-manifest.json.sig "${pins[@]}" | tee second/next.txt
grep -qx 'sequence=2' second/next.txt || { echo "FAIL: the next manifest sequence is not 2" >&2; exit 1; }
tool ledger --revocations "$REPO/release/revocations.json" --previous assets/kynex-revocations.json \
  --out second/ledger.json "${pins[@]}"
[[ "$(jq .sequence second/ledger.json)" == 2 ]] || { echo "FAIL: the next ledger sequence is not 2" >&2; exit 1; }
echo "next ledger sequence: 2"
openssl pkeyutl -sign -inkey metadata.key -rawin -in second/ledger.json -out second/ledger.sig
tool envelope --ledger second/ledger.json --signature second/ledger.sig --out second/kynex-revocations.json "${pins[@]}"

echo "== 10. Negative checks"
check() { tool check --folder negative --tag "v$VERSION" --notes "${1:-meta/release-notes.md}" --badging badging.txt --signers signers.txt "${pins[@]}"; }
reset() { rm -rf negative; cp -r assets negative; }
reset; cp metadata/manifest-source.json negative/; refuse "extra asset" ExtraAsset check
reset; : > empty.txt; refuse "no notes" NoReleaseNotes check empty.txt
reset; printf 'x' >> "negative/kynex-$VERSION.apk"; refuse "changed APK" ApkMismatch check
reset
refuse "other pinned certificate" ManifestInvalid tool check --folder negative --tag "v$VERSION" --notes meta/release-notes.md \
  --badging badging.txt --signers signers.txt --public-key "$PUBLIC_KEY" --certificate "$(printf 'f%.0s' {1..64})"
refuse "production pins, not the test key" ManifestInvalid tool check --folder negative --tag "v$VERSION" --notes meta/release-notes.md \
  --badging badging.txt --signers signers.txt
refuse "same version again" VersionNotHigher tool next --version "$VERSION" --version-code 300 --previous-manifest assets/kynex-manifest.json \
  --previous-signature assets/kynex-manifest.json.sig "${pins[@]}"
refuse "same version code again" VersionCodeNotHigher tool next --version 0.3.0 --version-code "$VERSION_CODE" --previous-manifest assets/kynex-manifest.json \
  --previous-signature assets/kynex-manifest.json.sig "${pins[@]}"
# A ledger signed with another key does not verify with the pinned metadata key.
openssl genpkey -algorithm ed25519 -out other.key
openssl pkeyutl -sign -inkey other.key -rawin -in metadata/ledger.json -out negative/ledger-other.sig
refuse "ledger signature does not verify" LedgerInvalid tool envelope --ledger metadata/ledger.json --signature negative/ledger-other.sig \
  --out negative/refused-envelope.json "${pins[@]}"
test ! -e negative/refused-envelope.json
# The tool writes no such envelope, so write it by hand in the same form.
printf '{"ledger":"%s","signature":"%s"}' "$(base64 -w0 metadata/ledger.json)" "$(base64 -w0 negative/ledger-other.sig)" > negative/bad-previous.json
refuse "ledger --previous with a bad signature" LedgerInvalid tool ledger --revocations "$REPO/release/revocations.json" \
  --previous negative/bad-previous.json --out negative/refused-ledger.json "${pins[@]}"
test ! -e negative/refused-ledger.json

echo "== 11. Encrypted offline backup of the signing key, and the restore check"
printf 'dryrun-backup-passphrase' > passphrase.txt
mkdir -p "$D/gnupg"; chmod 700 "$D/gnupg"
gpg --batch --quiet --homedir "$D/gnupg" --pinentry-mode loopback --passphrase-file passphrase.txt \
  --symmetric --cipher-algo AES256 --output test.keystore.gpg test.keystore
echo "backup is not the plain keystore: $(cmp -s test.keystore.gpg test.keystore && echo no || echo yes)"
gpg --batch --quiet --homedir "$D/gnupg" --pinentry-mode loopback --passphrase-file passphrase.txt --decrypt --output restored.keystore test.keystore.gpg
RESTORED=$(keytool -list -v -keystore restored.keystore -storepass dryrun-store -alias kynex | sed -n 's/^\s*SHA256: //p' | tr -d ':' | tr 'A-F' 'a-f')
[[ "$RESTORED" == "$CERT" ]]
echo "restored fingerprint equals the APK certificate: yes"
printf 'wrong' > wrong.txt
if gpg --batch --quiet --homedir "$D/gnupg" --pinentry-mode loopback --passphrase-file wrong.txt --decrypt --output wrong.keystore test.keystore.gpg 2>/dev/null; then
  echo "FAIL: a wrong passphrase decrypted the backup" >&2
  exit 1
fi
echo "a wrong passphrase does not decrypt: yes"
echo "== Dry run passed"
