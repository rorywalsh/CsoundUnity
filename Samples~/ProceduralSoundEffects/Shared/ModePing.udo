; One behaviour: a single struck resonance, from the hit to a silent end.
; Builds on ModeQ.

#ifndef CSU_MODEPING_UDO
#define CSU_MODEPING_UDO ##

#include "ModeQ.udo"

; A tick, a blip, a drop, one mode of a struck body.
;   freq   the mode's frequency in Hz
;   decay  seconds to drop 40 dB
;   amp    level at the strike
opcode ModePing(freq:i, decay:i, amp:i):a
  ; A one-sample impulse keeps the excitation spectrum independent of ksmps.
  aRing = mode(mpulse(amp, 0), freq, ModeQ(decay, freq))
  ; Fade the last fifth so the voice ends without a discontinuity.
  xout(aRing * linseg:a(1, decay * 0.8, 1, decay * 0.2, 0))
endop

opcode ModePing(freq:i, decay:i):a
  xout(ModePing(freq, decay, 1))
endop

#endif
