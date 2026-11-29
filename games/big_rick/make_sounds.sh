#!/bin/sh
# Synthesise BIG RICK's sounds (CC0, made here with ffmpeg's expression generator). Output: $1/<name>.ogg
O="${1:-.}"
mk() {  # mk name seconds expr [filters]
  ffmpeg -hide_banner -loglevel error -y -f lavfi -i "aevalsrc='$3':s=22050:d=$2" ${4:+-af "$4"} -c:a libvorbis -q:a 3 "$O/$1.ogg"
}
# A long wet burp: a low buzzy fundamental sliding down, with noise, swelling then dying.
mk burp 1.3 "0.9*sin(2*PI*(70-25*t)*t + 3*sin(2*PI*23*t))*(0.6+0.4*sin(2*PI*31*t))*min(1,t*8)*max(0,1-t/1.3) + 0.25*(random(0)*2-1)*max(0,1-t/1.3)" "lowpass=f=900,volume=2.2"
# Hiccup: a short squeaky chirp up.
mk hiccup 0.28 "0.8*sin(2*PI*(300+1400*t)*t)*exp(-12*t)*min(1,t*60)" "volume=1.6"
# Belly laugh: HO HO HO, three low vowel bursts with a wobble.
mk laugh 1.6 "0.8*sin(2*PI*(110-12*mod(t,0.5))*t + 2*sin(2*PI*220*t))*(lt(mod(t,0.5),0.32))*sin(PI*mod(t,0.5)/0.32)*(1-t/1.9)" "lowpass=f=1400,volume=2.0"
# Chewing: squelchy bursts.
mk chew 1.8 "0.7*(random(0)*2-1)*(0.5+0.5*sin(2*PI*5*t))^3*(1-t/2)" "bandpass=f=420:width_type=h:w=380,volume=3.5"
# BLEGH: a growl sliding down.
mk blegh 0.9 "0.9*sin(2*PI*(240-180*t)*t + 4*sin(2*PI*40*t))*min(1,t*20)*max(0,1-t/0.9) + 0.3*(random(0)*2-1)*max(0,1-t/0.9)" "lowpass=f=1600,volume=2.0"
# Snore: a slow rumbling in-breath and a whistle out.
mk snore 2.4 "0.8*(random(0)*2-1)*sin(PI*min(t,1.3)/1.3)*(0.6+0.4*sin(2*PI*28*t))*lt(t,1.3) + 0.3*sin(2*PI*(500-120*(t-1.4))*t)*gt(t,1.4)*sin(PI*(t-1.4)/1.0)" "lowpass=f=700,volume=2.5"
# Sizzle: the grill.
mk sizzle 1.2 "0.5*(random(0)*2-1)*(0.7+0.3*sin(2*PI*13*t))*min(1,t*10)*max(0,1-t/1.2)" "highpass=f=3000,volume=1.2"
# Whoa: a wobbly rising-falling vowel.
mk whoa 1.0 "0.8*sin(2*PI*(140+60*sin(PI*t))*t + 2*sin(2*PI*9*t))*sin(PI*t)" "lowpass=f=1200,volume=2.0"
# Stomp: a huge low thump.
mk stomp 0.8 "1.0*sin(2*PI*(55-30*t)*t)*exp(-5*t) + 0.5*(random(0)*2-1)*exp(-18*t)" "lowpass=f=400,volume=2.6"
# Inhale: the long suck before the burp.
mk inhale 1.0 "0.5*(random(0)*2-1)*t*(1.1-t)" "bandpass=f=1200:width_type=h:w=900,volume=3.0"
# Gulp: mouth hit / swallow.
mk gulp 0.35 "0.9*sin(2*PI*(180+260*t)*t)*exp(-9*t)*min(1,t*40)" "lowpass=f=1200,volume=2.0"
