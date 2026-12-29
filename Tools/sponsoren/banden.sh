#!/bin/bash
# Bandenwerbung der erfundenen Marken: ein Bild 1024 x 2048 mit zehn Streifen (je 1024 x 204, von oben nach unten wie Sponsoren.Alle). Braucht Edge oder Chrome.
cd "$(dirname "$0")/../.."; Z=Assets/GT/Resources/Sponsoren; T=$(mktemp -d)
E="${BROWSER_EXE:-/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe}"
perl - "$T" <<'PL'
use utf8; my $T=$ARGV[0];
my @m=(
 ['KRAXO','font-family="Arial Black" font-style="italic"','#d8121c','#f2f2f2','#151515','REIFEN'],
 ['BRIZZL','font-family="Impact" font-style="italic" letter-spacing=".04em"','#5dff2a','#101312','#37c414','ENERGY'],
 ['Flupp','font-family="Segoe Script" font-weight="900"','#ffffff','#c30f1f','#7a0712','COLA'],
 ['DONNERGUMMI','font-family="Arial Black"','#111111','#ffc800','#141414','MATTEN &amp; MEHR'],
 ['MOOSBERG','font-family="Georgia" font-weight="900"','#e9c462','#0e4a2c','#d8ae45','BREMSEN'],
 ['quarzo','font-family="Verdana" font-weight="900" letter-spacing="-.04em"','#12265c','#dfe5ec','#2fa8e0','UHREN'],
 ['KNURPS','font-family="Cooper Black, Arial Black"','#ffe23c','#6a1ba8','#ff7a1a','CHIPS'],
 ['PIXELHORN','font-family="Consolas" font-weight="900"','#ffffff','#4617b8','#18d0e8','SPIELE'],
 ['WUMMS!','font-family="Impact" letter-spacing=".02em"','#ffffff','#e0187f','#16121a','AUDIO'],
 ['TURBOLINO','font-family="Bahnschrift, Arial Black" font-weight="900" font-style="italic"','#ffffff','#10307e','#e01a24','MOTORÖL'],
);
my $s=''; for my $i(0..9){ my($t,$f,$c,$bg,$a,$z)=@{$m[$i]}; my $y=$i*204;
 $s.=qq(<g transform="translate(0 $y)"><rect width="1024" height="204" fill="$bg"/><path d="M0 0h70l-46 204h-24z" fill="$a"/><path d="M1024 204h-190l46-204h144z" fill="$a"/>)
   .qq(<text x="440" y="142" text-anchor="middle" font-size="140" textLength="640" lengthAdjust="spacingAndGlyphs" $f fill="$c">$t</text>)
   .qq(<text x="440" y="188" text-anchor="middle" font-size="34" font-family="Arial" font-weight="900" letter-spacing=".3em" fill="$c">$z</text></g>); }
open my $f,'>:utf8',"$T/b.html"; print $f qq(<!doctype html><meta charset="utf-8"><body style="margin:0;background:#222"><svg width="1024" height="2048" style="display:block">$s</svg>); close $f;
PL
"$E" --headless=new --disable-gpu --hide-scrollbars --no-first-run --user-data-dir="$(cygpath -w "$T/p")" --window-size=1024,2048 --screenshot="$(cygpath -w "$PWD/$Z/banden.png")" "file:///$(cygpath -m "$T/b.html")" >/dev/null 2>&1; ls -la $Z/banden.png
