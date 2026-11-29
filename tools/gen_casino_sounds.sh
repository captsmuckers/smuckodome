#!/bin/sh
# Synthesised casino sounds (no samples, no licences): audio/<event>/casino_*.ogg. Re-run to regenerate.
#   tools/gen_casino_sounds.sh
cd "$(dirname "$0")/.."
gen() {   # event, ffmpeg aevalsrc expression, duration
  mkdir -p "audio/$1"
  ffmpeg -loglevel error -y -f lavfi -i "aevalsrc='$2':s=44100:d=$3" -af "volume=0.8" -c:a libvorbis -q:a 4 "audio/$1/casino_$1.ogg"
}
gen hiccup "0.6*sin(2*PI*(500*t+4000*t*t))*exp(-22*t)" 0.16
gen gulp "0.7*sin(2*PI*(200*t-300*t*t))*exp(-14*t)+0.5*sin(2*PI*(170*(t-0.2)-250*(t-0.2)*(t-0.2)))*exp(-14*(t-0.2))*gt(t,0.2)" 0.45
gen clink "0.4*(sin(2*PI*2600*t)+0.7*sin(2*PI*3900*t)+0.4*sin(2*PI*5300*t))*exp(-7*t)" 0.7
gen snore "0.5*(random(0)*2-1)*(0.5+0.5*sin(2*PI*28*t))*pow(sin(PI*t/1.3),2)" 1.3
gen bell "0.35*(sin(2*PI*880*t)+0.6*sin(2*PI*1320*t)+0.3*sin(2*PI*2210*t))*exp(-2.5*t)" 1.6
gen whistle "0.35*sin(2*PI*2300*t+3*sin(2*PI*28*t))*min(1,t*30)*min(1,(0.7-t)*20)" 0.7
gen reels "0.4*sin(2*PI*1400*t)*gt(sin(2*PI*18*t),0.85)" 0.9
gen clunk "0.8*sin(2*PI*(140*t-200*t*t))*exp(-25*t)+0.3*(random(0)*2-1)*exp(-60*t)" 0.2
gen trombone "0.3*(sin(2*PI*(233*lt(t,0.4)+220*gte(t,0.4)*lt(t,0.8)+208*gte(t,0.8)*lt(t,1.2)+196*gte(t,1.2))*t+2*gte(t,1.2)*sin(2*PI*6*t))+0.4*sin(4*PI*(233*lt(t,0.4)+220*gte(t,0.4)*lt(t,0.8)+208*gte(t,0.8)*lt(t,1.2)+196*gte(t,1.2))*t))*min(1,(2.2-t)*3)" 2.2
gen dice "0.5*(random(0)*2-1)*(exp(-40*t)+0.7*exp(-40*abs(t-0.12))+0.5*exp(-40*abs(t-0.25))+0.3*exp(-40*abs(t-0.36)))" 0.5
gen cash "0.3*(sin(2*PI*1046*t)*lt(t,0.12)+sin(2*PI*1318*t)*gte(t,0.12)*lt(t,0.24)+sin(2*PI*1568*t)*gte(t,0.24)*lt(t,0.36)+sin(2*PI*2093*t)*gte(t,0.36))*exp(-3*(t-0.36)*gte(t,0.36))" 0.9
gen tick "0.5*sin(2*PI*1900*t)*exp(-90*t)" 0.05
gen puff "0.5*(random(0)*2-1)*sin(PI*t/0.35)*exp(-4*t)" 0.35
echo "done"
