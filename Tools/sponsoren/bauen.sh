#!/bin/bash
# Zeichnet die Aufkleber (Logos erfundener Marken, Startnummern) der Sponsoren-Lackierungen als PNG mit Alphakanal.
# Oben 500 px: Seitenansicht 450 x 130 cm (links = vorne auf der linken Seite), darunter 524 px: Draufsicht 450 x 200 cm (rechts = vorne).
# Braucht Edge oder Chrome (headless). Farben und Muster stehen in Sponsoren.cs, Aufteilung in Lack.shader.
cd "$(dirname "$0")/../.."; Z=Assets/GT/Resources/Sponsoren; T=$(mktemp -d)
E="${BROWSER_EXE:-/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe}"
perl - "$T" <<'PL'
use utf8; my $T=$ARGV[0];
# Marke: Text, Schrift, Farbe, Rand, Zeichen
my %m=(
 kraxo=>['KRAXO','font-family="Arial Black" font-style="italic"','#d8121c','#ffffff'],
 brizzl=>['BRIZZL','font-family="Impact" font-style="italic" letter-spacing=".04em"','#5dff2a','#0a0a0a'],
 flupp=>['Flupp','font-family="Segoe Script" font-weight="900"','#ffffff','#b80d1c'],
 donner=>['DONNERGUMMI','font-family="Arial Black"','#111111','#ffd200'],
 moos=>['MOOSBERG','font-family="Georgia" font-weight="900" letter-spacing=".05em"','#e9c462','#0c3320'],
 quarzo=>['quarzo','font-family="Verdana" font-weight="900" letter-spacing="-.04em"','#12265c','#ffffff'],
 knurps=>['KNURPS','font-family="Cooper Black, Arial Rounded MT Bold, Arial Black"','#ffe23c','#5a1590'],
 pixel=>['PIXELHORN','font-family="Consolas" font-weight="900"','#ffffff','#3b12a0'],
 wumms=>['WUMMS!','font-family="Impact" letter-spacing=".02em"','#ffffff','#c01070'],
 turbo=>['TURBOLINO','font-family="Bahnschrift, Arial Black" font-weight="900" font-style="italic"','#ffffff','#c8101c'],
);
my @k=qw(kraxo brizzl flupp donner moos quarzo knurps pixel wumms turbo); my @nr=(7,23,4,51,12,36,9,64,17,3);
my %zu=(kraxo=>'REIFEN',brizzl=>'ENERGY',flupp=>'COLA',donner=>'MATTEN & MEHR',moos=>'BREMSEN',quarzo=>'UHREN',knurps=>'CHIPS',pixel=>'SPIELE',wumms=>'AUDIO',turbo=>'MOTORÖL');
sub logo { my($k,$x,$y,$w,$h,$r,$zus)=@_; my($t,$f,$c,$o)=@{$m{$k}}; $t=~s/&/&amp;/g; my $z=$zu{$k}; $z=~s/&/&amp;/g; my $hh=$zus?$h*.74:$h;
 my $s=sprintf('<g transform="translate(%g %g) rotate(%g)"><text x="0" y="%g" text-anchor="middle" font-size="%g" textLength="%g" lengthAdjust="spacingAndGlyphs" %s fill="%s" stroke="%s" stroke-width="%g" paint-order="stroke" stroke-linejoin="round">%s</text>',$x,$y,$r,$zus?$hh*.42:$hh*.36,$hh,$w,$f,$c,$o,$hh*.17,$t);
 $s.=sprintf('<text x="0" y="%g" text-anchor="middle" font-size="%g" font-family="Arial" font-weight="900" letter-spacing=".25em" fill="%s" stroke="%s" stroke-width="%g" paint-order="stroke">%s</text>',$hh*.42+$h*.3,$h*.25,$c,$o,$h*.06,$z) if $zus;
 $s.'</g>' }
sub schild { my($k,$x,$y,$w,$h,$r)=@_; my($c,$o)=@{$m{$k}}[2,3]; sprintf('<g transform="translate(%g %g) rotate(%g)"><rect x="%g" y="%g" width="%g" height="%g" rx="%g" fill="%s"/></g>',$x,$y,$r,-$w/2-2,-$h/2,$w+4,$h,$h*.18,$o).logo($k,$x,$y,$w,$h*.8,$r,0) }
sub nr { my($n,$x,$y,$s,$r)=@_; sprintf('<g transform="translate(%g %g) rotate(%g)"><rect x="%g" y="%g" width="%g" height="%g" rx="%g" fill="#fff" stroke="#111" stroke-width="%g"/><text x="0" y="%g" text-anchor="middle" font-size="%g" font-family="Impact" font-style="italic" fill="#111">%s</text></g>',$x,$y,$r,-$s*.62,-$s*.5,$s*1.24,$s,$s*.12,$s*.035,$s*.33,$s*.92,$n) }
for my $i(0..9){ my $k=$k[$i]; my @a=map{$k[($i+$_)%10]}(1,2,3,4,6,7); my $n=$nr[$i];
 my $seite=nr($n,152,70,37,0).logo($k,256,70,116,26,0,1).schild($a[0],384,46,46,9,0).schild($a[1],66,46,46,9,0).schild($a[2],180,99,44,7.5,0).schild($a[3],262,99,44,7.5,0);
 my $oben=logo($k,378,100,92,24,-90,1).schild($a[4],412,100,44,9,-90).nr($n,205,100,58,90).logo($k,20,100,110,17,90,0).schild($a[5],262,100,60,9,-90);
 open my $f,'>:utf8',"$T/$i.html"; print $f qq(<!doctype html><meta charset="utf-8"><body style="margin:0;background:transparent"><svg width="2048" height="1024" style="display:block"><svg x="0" y="0" width="2048" height="500" viewBox="0 0 450 130" preserveAspectRatio="none">$seite</svg><svg x="0" y="500" width="2048" height="524" viewBox="0 0 450 200" preserveAspectRatio="none">$oben</svg></svg>); close $f }
PL
for i in 0 1 2 3 4 5 6 7 8 9; do
  "$E" --headless=new --disable-gpu --hide-scrollbars --no-first-run --user-data-dir="$(cygpath -w "$T/p$i")" --default-background-color=00000000 --window-size=2048,1024 --screenshot="$(cygpath -w "$PWD/$Z/s$i.png")" "file:///$(cygpath -m "$T/$i.html")" >/dev/null 2>&1 &
  [ $((i%4)) = 3 ] && wait
done; wait; ls -la $Z/*.png
