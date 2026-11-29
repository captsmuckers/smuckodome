#!/bin/sh
# Synthesised slot machine sounds (no samples, no licences): audio/slot_<event>/casino_slot_<event>.ogg.
# Same recipe as tools/gen_casino_sounds.sh. Re-run to regenerate.
#   tools/gen_slot_sounds.sh
cd "$(dirname "$0")/.."
gen() {   # event, ffmpeg aevalsrc expression, duration
  mkdir -p "audio/$1"
  ffmpeg -loglevel error -y -f lavfi -i "aevalsrc='$2':s=44100:d=$3" -af "volume=0.8" -c:a libvorbis -q:a 4 "audio/$1/casino_$1.ogg"
}
# The lever: a ratchet going down (clicks speeding up), then the spring snapping back.
gen slot_lever "0.5*sin(2*PI*2400*t)*exp(-200*mod(t,0.045))*lt(t,0.3)+0.7*sin(2*PI*(110*t))*exp(-18*(t-0.3))*gte(t,0.3)+0.25*(random(0)*2-1)*exp(-50*(t-0.3))*gte(t,0.3)" 0.55
# The reels: a whirring rattle (fast clicks over a low hum), about as long as a spin.
gen slot_spin "(0.28*sin(2*PI*1500*t)*gt(sin(2*PI*26*t),0.6)+0.12*sin(2*PI*95*t)*(0.6+0.4*sin(2*PI*7*t)))*min(1,t*12)*min(1,(1.6-t)*5)" 1.6
# A reel landing: a heavy thunk with a click on top.
gen slot_stop "0.9*sin(2*PI*(95*t-120*t*t))*exp(-30*t)+0.35*sin(2*PI*2100*t)*exp(-120*t)" 0.22
# A small win: two bright dings.
gen slot_win "0.3*(sin(2*PI*1568*t)*lt(t,0.14)+sin(2*PI*2093*t)*gte(t,0.14))*exp(-6*(t-0.14)*gte(t,0.14))+0.1*sin(2*PI*3136*t)*exp(-8*t)" 0.6
# A big win: a rising arpeggio played three times, then a held chord.
gen slot_bigwin "0.25*sin(2*PI*(523*lt(mod(t,0.48),0.12)+659*gte(mod(t,0.48),0.12)*lt(mod(t,0.48),0.24)+784*gte(mod(t,0.48),0.24)*lt(mod(t,0.48),0.36)+1046*gte(mod(t,0.48),0.36))*t)*lt(t,1.44)+0.2*(sin(2*PI*523*t)+sin(2*PI*659*t)+sin(2*PI*784*t))*gte(t,1.44)*exp(-1.5*(t-1.44))" 2.8
# Coins pouring into the tray: lots of little metallic clinks.
gen slot_coins "0.3*(sin(2*PI*3300*t)+0.6*sin(2*PI*4700*t))*exp(-90*mod(t,0.061))*(0.5+0.5*sin(2*PI*3.1*t))*min(1,(1.4-t)*4)" 1.4
echo "done"
