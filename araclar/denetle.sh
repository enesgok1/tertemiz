#!/bin/bash
# Tam denetim: bir kez derler, sonra testleri üç parça halinde ve yazım biçimi denetimlerini aynı anda çalıştırır.
#
#   bash araclar/denetle.sh            hepsi
#   bash araclar/denetle.sh testler    yalnızca testler
#
# 0 dönerse her şey temizdir. Ayrıntılı günlükler cikti/denetim klasöründe kalır.
cd "$(dirname "$0")/.." || exit 1
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
DOTNET="$LOCALAPPDATA/Microsoft/dotnet/dotnet.exe"
[ -x "$DOTNET" ] || DOTNET=dotnet
LOGS=cikti/denetim
mkdir -p "$LOGS"
SECONDS=0

if ! "$DOTNET" build Tertemiz.slnx -v q > "$LOGS/derleme.log" 2>&1; then
  grep -E "error|Hata" "$LOGS/derleme.log" | sed 's/ \[[A-Z]:.*//' | sort -u | cut -c1-260 | head -40
  echo "Derlenmedi."
  exit 1
fi

run_tests() { # ad, süzgeç
  local log="$LOGS/test-$1.log"
  "$DOTNET" test tests/Tertemiz.Tests --no-build -v q --logger "console;verbosity=normal" --filter "$2" > "$log" 2>&1
  local result=$?
  grep -vE "^  (Başarılı|Passed) " "$log" | grep -A14 -E "^  (Başarısız|Failed) " | cut -c1-260 | head -70
  echo "$1: $(grep -E "^(Toplam test|     (Geçti|Başarısız|Atlandı|Passed|Failed|Skipped)|Test Çalıştırması| Toplam süre)" "$log" | sort -u | tr -s ' \r\n' ' ')"
  return $result
}

check_format() { # proje klasörü
  local log
  log="$LOGS/bicim-$(basename "$1").log"
  "$DOTNET" format "$1" --verify-no-changes --no-restore > "$log" 2>&1
  local result=$?
  [ $result -eq 0 ] || cut -c1-240 "$log" | head -15
  echo "biçim $(basename "$1"): $([ $result -eq 0 ] && echo temiz || echo BOZUK)"
  return $result
}

FIRST="Screens.Scan Screens.Settings Screens.ScreenReader Screens.Quarantine"
IN_FIRST="$(printf '|FullyQualifiedName~%s' $FIRST)"
NOT_IN_FIRST="$(printf '&FullyQualifiedName!~%s' $FIRST)"

JOBS=()
run_tests ekranlar-1 "${IN_FIRST:1}" & JOBS+=($!)
run_tests ekranlar-2 "FullyQualifiedName~Screens$NOT_IN_FIRST" & JOBS+=($!)
run_tests cekirdek "FullyQualifiedName!~Screens" & JOBS+=($!)
if [ "$1" != testler ]; then
  for project in src/Tertemiz.Core src/Tertemiz.App tests/Tertemiz.Tests tests/Tertemiz.SmokeTest; do
    check_format "$project" & JOBS+=($!)
  done
fi

FAILED=0
for job in "${JOBS[@]}"; do
  wait "$job" || FAILED=1
done
echo "$([ $FAILED -eq 0 ] && echo "Hepsi temiz" || echo "SORUN VAR"), $SECONDS sn"
exit $FAILED
