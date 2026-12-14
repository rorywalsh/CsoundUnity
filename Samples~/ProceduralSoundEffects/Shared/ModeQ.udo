; One behaviour: the Q a mode needs to die out in a given time.
; Leaf of the Procedural Sound Effects library, includes nothing.

#ifndef CSU_MODEQ_UDO
#define CSU_MODEQ_UDO ##

; A mode resonance drops 40 dB in about 1.466 * Q / frequency seconds, so asking for a decay
; time fixes the Q. Every struck material needs this, whatever its modal ratios are.
;   decay  seconds to drop 40 dB
;   freq   the mode's frequency in Hz
opcode ModeQ(decay:i, freq:i):i
  xout(max(1, decay * freq / 1.466))
endop

#endif
