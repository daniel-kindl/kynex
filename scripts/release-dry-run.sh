#!/usr/bin/env bash
# Run the signing path of release.yml locally with throwaway keys: sign the APK,
# check the version, write the manifest source, sign the metadata with openssl,
# check the release assets (the "draft" folder), refuse bad assets, and make and
# restore an encrypted backup of the signing key. It uses no production key and
# no network. It deletes the throwaway keys at the end. It does not run the
# prepare, ledger or envelope commands of the release tool; the release tool
# tests cover them.
# Usage: scripts/release-dry-run.sh <release APK of version 0.2.0, code 200> [work folder]
# Needs: the Android build tools (ANDROID_HOME), keytool, jq, gpg, openssl 3 or
# later, and a Release build of tools/Kynex.ReleaseTool. Set OPENSSL_COMMAND to
# run another openssl binary.
set -euo pipefail
if [[ $# -lt 1 || $# -gt 2 ]]; then
  echo "Usage: scripts/release-dry-run.sh <release APK> [work folder]" >&2
  exit 2
fi
REPO=$(cd "$(dirname "$0")/.." && pwd)
SOURCE_APK=$(realpath "$1")
D=$(realpath -m "${2:-$(mktemp -d)}")
mkdir -p "$D/release" "$D/draft"
trap 'rm -rf "$D/test.keystore" "$D/restored.keystore" "$D/metadata.key" "$D/passphrase.txt" "$D/gnupg" "$D/kynex-release.keystore"' EXIT
openssl() { ${OPENSSL_COMMAND:-command openssl} "$@"; }
echo "Work folder: $D"
tools=$(ls -d "$ANDROID_HOME"/build-tools/* | sort -V | tail -1)
tool() { dotnet run --project "$REPO/tools/Kynex.ReleaseTool" --configuration Release --no-build -- "$@"; }
VERSION=0.2.0; VERSION_CODE=200
cd "$D"; umask 077

echo "== 1. Throwaway APK signing key (stands in for the GitHub secret)"
keytool -genkeypair -keystore test.keystore -storetype PKCS12 -storepass dryrun-store -keypass dryrun-store \
  -alias kynex -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=Kynex Dry Run, O=Synthetic" > /dev/null 2>&1
KEYSTORE_BASE64=$(base64 -w0 test.keystore)

echo "== 2. Throwaway metadata key (owner step, offline)"
openssl genpkey -algorithm ed25519 -out metadata.key
PUBLIC_KEY=$(openssl pkey -in metadata.key -pubout -outform DER | tail -c 32 | base64)

echo "== 3. Sign job: decode the keystore and sign, as release.yml does"
KEYSTORE_PASSWORD=dryrun-store KEY_PASSWORD=dryrun-store
export KEYSTORE_PASSWORD KEY_PASSWORD
keystore="$D/kynex-release.keystore"
printf '%s' "$KEYSTORE_BASE64" | base64 --decode > "$keystore"
"$tools/apksigner" sign --ks "$keystore" --ks-key-alias kynex --ks-pass env:KEYSTORE_PASSWORD --key-pass env:KEY_PASSWORD \
  --v4-signing-enabled false --out "release/kynex-$VERSION.apk" "$SOURCE_APK"
rm -f "$keystore"
"$tools/apksigner" verify --print-certs "release/kynex-$VERSION.apk" > signers.txt
"$tools/aapt2" dump badging "release/kynex-$VERSION.apk" > badging.txt
# Build-tools 36 writes "Signer #1 certificate ...", and build-tools 37 "V3.0 Signer: certificate ...".
CERT=$(sed -n 's/^\(Signer #1\|V[0-9.]* Signer:\) certificate SHA-256 digest: //p' signers.txt | head -1)
echo "signers: $(grep -c 'certificate SHA-256 digest' signers.txt), debug signer gone: $(grep -c 'Android Debug' signers.txt || true)"
grep -E "^package:|^minSdk|^native-code" badging.txt | cut -c1-90

echo "== 4. Plan job: first release"
tool next --version "$VERSION" --version-code "$VERSION_CODE" --public-key "$PUBLIC_KEY" --certificate "$CERT" | tee next.txt
SEQUENCE=$(sed -n 's/^sequence=//p' next.txt)

echo "== 5. Sign job: manifest source"
tool manifest --apk "release/kynex-$VERSION.apk" --badging badging.txt --signers signers.txt --version "$VERSION" \
  --version-code "$VERSION_CODE" --sequence "$SEQUENCE" --out release/manifest-source.json --public-key "$PUBLIC_KEY" --certificate "$CERT"

echo "== 6. Owner steps from docs/release/update-metadata.md, offline"
jq -cSj . release/manifest-source.json > kynex-manifest.json
cmp kynex-manifest.json release/manifest-source.json && echo "manifest source is already canonical"
openssl pkeyutl -sign -inkey metadata.key -rawin -in kynex-manifest.json -out kynex-manifest.json.sig
test "$(wc -c < kynex-manifest.json.sig)" -eq 64
jq -n --argjson t "$(date +%s)" '{apkSha256:[],issuedAt:$t,repository:"daniel-kindl/kynex",schemaVersion:1,sequence:1,versions:[]}' > ledger-source.json
jq -cSj . ledger-source.json > ledger.json
openssl pkeyutl -sign -inkey metadata.key -rawin -in ledger.json -out ledger.sig
jq -cSjn --arg l "$(base64 -w0 ledger.json)" --arg s "$(base64 -w0 ledger.sig)" '{ledger:$l,signature:$s}' > kynex-revocations.json

echo "== 7. Check job: the draft as the owner left it"
cp "release/kynex-$VERSION.apk" kynex-manifest.json kynex-manifest.json.sig kynex-revocations.json draft/
printf 'Synthetic dry-run notes.\n' > notes.txt
check() { tool check --folder draft --tag "v$VERSION" --notes "${1:-notes.txt}" --badging badging.txt --signers signers.txt --public-key "$PUBLIC_KEY" --certificate "$CERT"; }
check; echo "exit=$?"

echo "== 8. Negative checks"
cp release/manifest-source.json draft/; check || echo "exit=$? (left-over manifest source)"; rm draft/manifest-source.json
: > empty.txt; check empty.txt || echo "exit=$? (no notes)"
cp "draft/kynex-$VERSION.apk" apk.bak; printf 'x' >> "draft/kynex-$VERSION.apk"; check || echo "exit=$? (changed APK)"; mv apk.bak "draft/kynex-$VERSION.apk"
tool check --folder draft --tag "v$VERSION" --notes notes.txt --badging badging.txt --signers signers.txt --public-key "$PUBLIC_KEY" --certificate "$(printf 'f%.0s' {1..64})" || echo "exit=$? (other pinned certificate)"
tool check --folder draft --tag "v$VERSION" --notes notes.txt --badging badging.txt --signers signers.txt || echo "exit=$? (production pins, not the test key)"
tool next --version "$VERSION" --version-code 300 --previous-manifest kynex-manifest.json --previous-signature kynex-manifest.json.sig --public-key "$PUBLIC_KEY" --certificate "$CERT" || echo "exit=$? (same version again)"
tool next --version 0.3.0 --version-code "$VERSION_CODE" --previous-manifest kynex-manifest.json --previous-signature kynex-manifest.json.sig --public-key "$PUBLIC_KEY" --certificate "$CERT" || echo "exit=$? (same version code again)"
tool next --version 0.3.0 --version-code 300 --previous-manifest kynex-manifest.json --previous-signature kynex-manifest.json.sig --public-key "$PUBLIC_KEY" --certificate "$CERT"

echo "== 9. Encrypted offline backup of the signing key, and the restore check"
printf 'dryrun-backup-passphrase' > passphrase.txt
mkdir -p "$D/gnupg"; chmod 700 "$D/gnupg"
gpg --batch --quiet --homedir "$D/gnupg" --pinentry-mode loopback --passphrase-file passphrase.txt \
  --symmetric --cipher-algo AES256 --output test.keystore.gpg test.keystore
echo "backup is not the plain keystore: $(cmp -s test.keystore.gpg test.keystore && echo no || echo yes)"
gpg --batch --quiet --homedir "$D/gnupg" --pinentry-mode loopback --passphrase-file passphrase.txt --decrypt --output restored.keystore test.keystore.gpg
RESTORED=$(keytool -list -v -keystore restored.keystore -storepass dryrun-store -alias kynex | sed -n 's/^\s*SHA256: //p' | tr -d ':' | tr 'A-F' 'a-f')
echo "restored fingerprint equals the APK certificate: $([[ "$RESTORED" == "$CERT" ]] && echo yes || echo no)"
printf 'wrong' > wrong.txt
gpg --batch --quiet --homedir "$D/gnupg" --pinentry-mode loopback --passphrase-file wrong.txt --decrypt --output wrong.keystore test.keystore.gpg 2>/dev/null || echo "a wrong passphrase does not decrypt: yes"
