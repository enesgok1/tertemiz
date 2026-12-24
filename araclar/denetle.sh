#!/bin/bash
# Tam denetim: bir kez derler, sonra testleri parçalar halinde ve yazım biçimi denetimini aynı anda çalıştırır.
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

# Boşluk, satır sonu ve using sırası. Kalan yazım kurallarını derleme denetler (EnforceCodeStyleInBuild); projeyi yeniden
# derleyen "dotnet format <proje>" bu yüzden gereksiz, testlerle birlikte çalışınca da bilgisayarı boğuyordu.
check_format() {
  local log="$LOGS/bicim.log" result=0
  "$DOTNET" format whitespace . --folder --verify-no-changes --include src/ tests/ > "$log" 2>&1 || result=1
  find src tests -name '*.cs' -not -path '*/obj/*' -not -path '*/bin/*' -print0 | LC_ALL=C xargs -0 awk '
    FNR == 1 { last = "" }
    /^namespace/ { nextfile }
    /^using / {
      name = tolower($0)
      kind = name ~ /=/ ? 3 : name ~ /^using static / ? 2 : name ~ /^using system[.;]/ ? 0 : 1
      sub(/^using (static )?/, "", name)
      sub(/;.*/, "", name)
      if (last != "" && kind name < last) { print FILENAME ": using sırası bozuk: " $0; bad = 1 }
      last = kind name
    }
    END { exit bad }' >> "$log" || result=1
  [ $result -eq 0 ] || cut -c1-240 "$log" | head -30
  echo "biçim: $([ $result -eq 0 ] && echo temiz || echo BOZUK)"
  return $result
}

# Bir süreçte ekran testleri sırayla çalışır; süreleri yakın olsun diye böyle bölündüler. Burada adı olmayan son parçaya düşer.
SCREENS=("ScreenReader" "Settings Programs" "Protection Startup")
REST="FullyQualifiedName~Screens"

JOBS=()
for index in "${!SCREENS[@]}"; do
  part="$(printf '|FullyQualifiedName~Screens.%s' ${SCREENS[$index]})"
  run_tests "ekranlar-$((index + 1))" "${part:1}" & JOBS+=($!)
  REST+="$(printf '&FullyQualifiedName!~Screens.%s' ${SCREENS[$index]})"
done
run_tests "ekranlar-$((${#SCREENS[@]} + 1))" "$REST" & JOBS+=($!)
run_tests cekirdek "FullyQualifiedName!~Screens" & JOBS+=($!)
if [ "$1" != testler ]; then
  check_format & JOBS+=($!)
fi

FAILED=0
for job in "${JOBS[@]}"; do
  wait "$job" || FAILED=1
done
echo "$([ $FAILED -eq 0 ] && echo "Hepsi temiz" || echo "SORUN VAR"), $SECONDS sn"
exit $FAILED
