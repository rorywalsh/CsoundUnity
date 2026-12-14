; Everything that moves through air: a pass going by, something leaving, and the envelopes
; their distance draws.
; Builds on SoftLimit.

#ifndef CSU_AIR_UDO
#define CSU_AIR_UDO ##

#include "SoftLimit.udo"

; How close the object is over one pass, and where it is.
;   dur    length of the pass in seconds
;   peak   where the closest point falls, 0 to 1 of the duration
;   sharp  0 a long smear, 1 a tight crack
; Returns the level curve, which leans past the peak the way a real pass does; a symmetric
; curve for brightness, so the lean does not fight the Doppler; and the signed distance from
; the closest point, counted in rise widths.
opcode AirFlightEnv(dur:i, peak:i, sharp:i):(k,k,k)
  iRise = 0.02 + 0.45 * (1 - sharp)
  iFall = iRise * 1.8
  kT line 0, dur, 1
  kD = (kT - peak) / iRise
  kLean = kD < 0 ? 1 : iFall / iRise
  xout(exp(-(kD * kD) / (2 * kLean * kLean)), exp(-(kD * kD) / 2), kD)
endop

; One pass, the whole object.
;   tone   band centre at the closest point, in Hz
;   size   0 thin air, 1 a heavy body
;   dopp   semitones the pass rises before the closest point and drops after it
;   amp    level at the closest point
;   var    spread of the per pass random, so repeats do not match
;   spin   depth of the turn of a tumbling blade
;   air    hiss that is not part of the band, the sound of passing close
;   dir    -1 right to left, 1 left to right
;   width  how far out of the centre the pass travels
opcode AirFlight(dur:i, peak:i, sharp:i, tone:i, size:i, dopp:i, amp:i, var:i, spin:i, air:i, dir:i, width:i):(a,a)
  iSpread random -0.3, 0.3
  iCentre = tone * (1 + var * iSpread)
  kEnv, kBright, kD AirFlightEnv dur, peak, sharp

  ; 1.6 puts most of the shift inside the part of the pass that is loud enough to hear.
  kShift = 2 ^ (-dopp * tanh(kD * 1.6) / 12)
  kBand = iCentre * kShift * (0.35 + 0.65 * kBright)

  aNoise noise amp, 0
  aAir butterbp aNoise, limit(kBand, 40, sr * 0.45), limit(kBand * 0.9, 20, sr * 0.3)
  aBody butterbp aNoise, limit(kBand * 0.22, 30, sr * 0.45), limit(kBand * 0.3, 20, sr * 0.3)
  ; A narrow low band carries little energy, so the body needs the make-up to meet the air, and
  ; the pair needs its own make-up for amp to read as the level that comes out.
  aOut = (aAir * (1 - size) + aBody * size * 2.2) * 2.5

  if air > 0 then
    aHiss butterhp aNoise, 2000
    aOut += aHiss * air * 0.5
  endif

  kTurn = 1
  if spin > 0 then
    kPhase phasor 3.5 / dur
    kTurn = 1 - spin * 0.55 * (0.5 + 0.5 * cos(6.28318 * kPhase))
  endif

  aOut = aOut * kEnv * kTurn

  ; The pass crosses the field: dir says which way, width how far out it goes.
  kPan = 0.5 + 0.5 * dir * width * tanh(kD * 1.2)
  xout(SoftLimit(aOut * sqrt(1 - kPan)), SoftLimit(aOut * sqrt(kPan)))
endop

; The plain pass, straight down the middle.
opcode AirFlight(dur:i, peak:i, sharp:i, tone:i, size:i, dopp:i, amp:i):(a,a)
  aL, aR AirFlight dur, peak, sharp, tone, size, dopp, amp, 0, 0, 0, 0, 0
  xout(aL, aR)
endop

; Something that leaves from where the listener stands and does not come back: an arrow, a
; thrown stone, a round going downrange. The distance only grows, so level, top end and pitch
; only fall.
;   exc       the excitation, normally noise; the caller owns it, so a voice can share a stream
;   dur       how long the object stays audible
;   attack    the launch ramp, in seconds
;   cut       low pass corner at the moment of release, in Hz
;   cutRatio  the fraction of that corner left at the far end
;   fade      how steeply distance takes the level away, 1 a drift, 8 a quick vanish
;   dopp      semitones the pitch drops over the sweep
;   dopStart  seconds before the drop begins
;   dopSweep  seconds the drop takes
;   amp       level at full attack and zero distance
;   panFrom   where it is at release, 0 left, 1 right
;   panTo     where it is when it fades out
;   tail      seconds the far corner is held; expseg carries the curve on past its last point,
;             so this has to outlast the note or the top end keeps falling
opcode AirDeparture(exc:a, dur:i, attack:i, cut:i, cutRatio:i, fade:i, dopp:i, dopStart:i, dopSweep:i, amp:i, panFrom:i, panTo:i, tail:i):(a,a)
  aPhase line 0, dur, 1
  aAttack limit aPhase / attack, 0, 1
  aDistance limit 1 - aPhase, 0, 1
  aGain = aAttack * aDistance ^ fade
  iFar = cut * cutRatio
  kDistanceCut expseg cut, dur, iFar, tail, iFar
  kSemis linseg 0, dopStart, 0, dopSweep, -dopp
  kCut = limit(kDistanceCut * semitone(kSemis), 30, sr * 0.4)
  aFlight butterhp exc, 60
  aFlight butterlp aFlight, kCut
  aFlight butterlp aFlight, kCut
  ; A band at the centre of what is left, so a deep Doppler reads as a body going away and not
  ; only as a hiss losing its top.
  kCentre = limit(0.63 * kCut, 20, sr * 0.4)
  aFocus butterbp aFlight, kCentre, 0.7 * kCentre
  aFlight += aFocus * (dopp / 12)
  kPan linseg panFrom, dur, panTo
  aL, aR pan2 aFlight * aGain * amp, kPan
  xout(aL, aR)
endop

; The plain departure, with the launch, the fade and the Doppler timing of an arrow.
opcode AirDeparture(dur:i, cut:i, dopp:i, amp:i):(a,a)
  aNoise noise 1, 0
  aL, aR AirDeparture aNoise, dur, 0.065, cut, 145 / 420, 3.4, dopp, dur * 0.045, dur * 0.46, amp, 0.55, 0.93, dur * 4
  xout(aL, aR)
endop

#endif
