; One behaviour: a ceiling that bends instead of clipping.
; Leaf of the Procedural Sound Effects library, includes nothing.

#ifndef CSU_SOFTLIMIT_UDO
#define CSU_SOFTLIMIT_UDO ##

; Small signals keep unity gain, loud ones lean on the ceiling and never cross it.
opcode SoftLimit(sig:a, ceiling:i):a
  xout(ceiling * tanh(sig / ceiling))
endop

; The ceiling the samples of this library share.
opcode SoftLimit(sig:a):a
  ; [Design] Headroom for this mix, expressed as a fraction of full scale.
  iDefaultCeiling = 0.92
  xout(SoftLimit(sig, iDefaultCeiling))
endop

; A pair, with the DC the curve would otherwise leave behind removed first.
opcode SoftLimitPair(left:a, right:a, ceiling:i):(a,a)
  xout(SoftLimit(dcblock2(left), ceiling), SoftLimit(dcblock2(right), ceiling))
endop

; The same curve used as a colour instead of a ceiling: the bend starts at any level, so
; quiet passages come out softer too. A voice or a bus wants this, a master output wants
; SoftLimit.
opcode Saturate(sig:a, ceiling:i):a
  xout(ceiling * tanh(sig))
endop

#endif
