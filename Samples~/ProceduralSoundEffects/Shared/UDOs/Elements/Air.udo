; SPDX-License-Identifier: MIT
; Air (element 3). Wind in the aura presets. Includes passing and departing sounds.
#ifndef CSU_ELEMENTS_AIR_UDO
#define CSU_ELEMENTS_AIR_UDO ##

#ifndef CSU_CORE_SPATIAL_UDO
#include "../Core/Spatial.udo"
#endif
#ifndef CSU_SOFTLIMIT_UDO
#include "../Core/SoftLimit.udo"
#endif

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

; -----------------------------------------------------------------------------
; ElemWindBed (Element 3)
; Wide-dynamic squall gusts + orbiting Doppler air streams + singing Karman/
; Aeolian whistles + storm-front driving rain bursts + gust pressure sub-buffet.
; -----------------------------------------------------------------------------
opcode ElemWindBed(kAmp:k, kTurb:k, kDet:k, kPit:k, kBrt:k, kWh:k, kMotion:k, kSubW:k):(a, a)
  aN1 noise 1, 0
  aN2 noise 1, 0
  aN3 noise 1, 0

  kOrbS1, kOrbS2, kOrbS3, kOrbC2 ElemOrbitField kTurb, kMotion
  kSlowL   rspline 0.22, 1.0, 0.22 + 0.55 * kTurb, 0.85 + 2.1 * kTurb
  kSlowL   = limit(kSlowL, 0.05, 1.0)
  kSquall1 rspline 0.0, 1.0, 0.16 + 0.35 * kTurb, 0.55 + 1.25 * kTurb
  kSquall2 rspline 0.0, 1.0, 0.19 + 0.38 * kTurb, 0.62 + 1.35 * kTurb
  kSquall1 = limit(kSquall1, 0.0, 1.0)
  kSquall2 = limit(kSquall2, 0.0, 1.0)
  kGEnv1   = 0.12 + 0.88 * (kSquall1 ^ 1.8)
  kGEnv2   = 0.12 + 0.88 * (kSquall2 ^ 1.8)

  kWOrbD  = (0.25 + 0.75 * kTurb) * (0.35 + 0.65 * limit(kMotion, 0, 1))
  kWDop1  = 1 + 0.055 * kOrbS1 * kWOrbD
  kWDop2  = 1 + 0.065 * kOrbS2 * kWOrbD
  kWDop3  = 1 + 0.055 * kOrbS3 * kWOrbD

  ; Low-frequency gust buffeting on ears/mic
  kFBuf   = limit(110 * kPit, 44, 250)
  aBufL   butterlp aN1 * kGEnv1, kFBuf
  aBufR   butterlp aN2 * kGEnv2, kFBuf * 1.08
  kBufMul = 2.1 + 1.8 * limit(kSubW, 0, 1)

  ; Dual orbiting airflow streams
  kFWind1 = limit((170 + 880 * kGEnv1 + 520 * kBrt) * kPit * kWDop1, 85, 4200)
  kFWind2 = limit((280 + 960 * kGEnv2 + 680 * kBrt) * kPit * kWDop3, 120, 4800)
  aWd1    butterbp aN1 * (0.20 + 1.35 * kGEnv1), kFWind1, kFWind1 * 0.72
  aWd2    butterbp aN2 * (0.20 + 1.35 * kGEnv2), kFWind2, kFWind2 * 0.68

  ; Singing Karman/Aeolian whistles blooming during gust crests
  kFWh1   = limit((250 + 760 * kGEnv1 + 140 * kSlowL) * kPit * kWDop2, 120, 3400)
  kFWh2   = limit(kFWh1 * 1.498 * kWDop3, 190, 4800)
  kWhEnv  = (0.06 + 1.15 * (kSquall1 ^ 1.55)) * kWh
  aWh1    mode aN1 * 0.080 * kWhEnv, kFWh1, 28
  aWh2    mode aN2 * 0.056 * kWhEnv, kFWh2, 34

  ; Storm-front driving rain bursts
  kRainAmt = limit((kDet - 0.15) * 1.18, 0, 1) * (0.35 + 0.85 * kGEnv2)
  kFRain   = limit((3400 + 3600 * kBrt) * kPit, 1800, sr * 0.40)
  aRainL   butterbp aN3 * kRainAmt, kFRain, kFRain * 0.85
  aRainR   butterbp aN1 * kRainAmt, kFRain * 1.11, kFRain * 0.85

  kWP1  = limit(0.5 + 0.38 * kOrbS1 * kWOrbD, 0.05, 0.95)
  kWP2  = limit(0.5 + 0.42 * kOrbS2 * kWOrbD, 0.05, 0.95)
  kWP3  = limit(0.5 + 0.44 * kOrbS3 * kWOrbD, 0.05, 0.95)
  ; [Design] The steady wind, gusts and whistle have independent mix weights.
  iWindWeight     = 1.30
  iGustWeight     = 0.90
  iWhistleWeight  = 1.25
  iOvertoneWeight = 1.15
  iRainWeight     = 0.72
  iDrive          = 1.12
  iOutputTrim     = 0.56
  aOutL = tanh((aBufL * kBufMul + aWd1 * sqrt(1 - kWP1) * iWindWeight + aWd2 * sqrt(1 - kWP3) * iGustWeight \
            + aWh1 * sqrt(1 - kWP2) * iWhistleWeight + aWh2 * sqrt(1 - kWP3) * iOvertoneWeight \
            + aRainL * iRainWeight) * iDrive) * iOutputTrim * kAmp
  aOutR = tanh((aBufR * kBufMul + aWd1 * sqrt(kWP1)     * iWindWeight + aWd2 * sqrt(kWP3)     * iGustWeight \
            + aWh1 * sqrt(kWP2)     * iWhistleWeight + aWh2 * sqrt(kWP3)     * iOvertoneWeight \
            + aRainR * iRainWeight) * iDrive) * iOutputTrim * kAmp
  xout(aOutL, aOutR)
endop

; Distant rolling sky thunder for stormy Wind presets
opcode ElemThunderRumbleVoice(iAmpIn:i, iPit:i):(a, a, i)
  iAmp  = iAmpIn * random:i(0.45, 1.0)
  iPan  random 0.15, 0.85
  iDur  random 1.5, 2.6
  aN1   noise 1, 0
  aN2   noise 1, 0
  kEnv1 expseg 0.01, 0.08, 1.0, iDur * 0.45, 0.45, max(0.1, iDur * 0.55 - 0.08), 0.001
  aR1   butterhp butterlp(aN1 * kEnv1, limit(160 * iPit, 75, 280)), 22
  aR2   delay butterhp(butterlp(aN2 * expseg(0.01, 0.12, 0.85, iDur * 0.65, 0.002), limit(115 * iPit, 55, 210)), 20), random:i(0.18, 0.42)
  aOut  = tanh((aR1 * 5.0 + aR2 * 5.2) * iAmp) * 0.52
  aL, aR pan2 aOut, iPan
  xout(aL, aR, iDur)
endop

opcode ElemAirSurge(aN1:a, aN2:a, iStr:i, iPit:i, iAir:i):(a, a, i)
  ; Wind Gust Whip: passing Doppler AirDeparture squall + twin Aeolian whistles
  iDur = 0.76
  kEnv expseg 0.01, 0.07, 1.0, 0.69, 0.002
  kFc  expseg limit(300 * iPit, 130, 1100), 0.14, limit(1850 * iPit, 550, 4800), 0.62, limit(340 * iPit, 140, 1300)
  aWh1 mode aN1 * kEnv * 0.11, limit(kFc * 0.58, 180, 3200), 22
  aWh2 mode aN2 * kEnv * 0.08, limit(kFc * 0.87, 260, 4400), 26
  aW1, aW2 AirDeparture aN2, iDur, 0.020, limit(1600 * iPit, 650, 4800), 0.18, 2.6, 8.5, 0.055, 0.52, 0.75 * iAir, 0.32, 0.68, 0.9
  iGustWeight  = 1.45
  iNearWhistle = 1.15
  iFarWhistle  = 0.65
  iAirWeight   = 1.35
  iOutputTrim  = 0.70
  aL   = tanh((butterbp(aN1 * kEnv, kFc, kFc * 0.68) * iGustWeight + aWh1 * iNearWhistle \
            + aWh2 * iFarWhistle + aW1 * iAirWeight) * iStr) * iOutputTrim
  aR   = tanh((butterbp(aN2 * kEnv, kFc * 1.08, kFc * 0.68) * iGustWeight + aWh1 * iFarWhistle \
            + aWh2 * iNearWhistle + aW2 * iAirWeight) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemAirBurst(aN1:a, aN2:a, iStr:i, iPit:i, iAir:i):(a, a, i)
  ; Thunderclap (Farnell Practical 17): jagged double crack + shock boom + 5 rolling sky echoes + gale gust
  iDur   = 2.10
  aCrk1  = butterbp(aN1 * expseg(1, 0.004, 0.55, 0.075, 0.001), 1950, 1800) * 2.4
  aCrk2  = delay(butterbp(aN2 * expseg(1, 0.003, 0.45, 0.060, 0.001), 2400, 2000), 0.042) * 1.8
  aBoomL = butterhp(butterlp(aN1 * expseg(1, 0.06, 0.80, 0.68, 0.002), 220), 24) * 7.2
  aBoomR = butterhp(butterlp(aN2 * expseg(1, 0.06, 0.80, 0.68, 0.002), 235), 24) * 7.2
  aE1    = delay(butterhp(butterlp(aN2 * expseg(0.01, 0.025, 1.0, 0.55, 0.002), 480), 26), 0.11) * 5.0
  aE2    = delay(butterhp(butterlp(aN1 * expseg(0.01, 0.035, 0.95, 0.72, 0.002), 300), 26), 0.27) * 5.6
  aE3    = delay(butterhp(butterlp(aN2 * expseg(0.01, 0.045, 0.90, 0.88, 0.002), 200), 24), 0.49) * 6.2
  aE4    = delay(butterhp(butterlp(aN1 * expseg(0.01, 0.060, 0.80, 1.05, 0.002), 140), 24), 0.78) * 6.8
  aE5    = delay(butterhp(butterlp(aN2 * expseg(0.01, 0.080, 0.65, 1.15, 0.002), 95),  22), 1.12) * 7.2
  aW1, aW2 AirDeparture aN1, 1.4, 0.022, limit(1400 * iPit, 550, 3800), 0.14, 2.0, 7.0, 0.03, 0.95, 0.35 * iAir, 0.36, 0.64, 1.8
  ; Alternate the louder echo between channels as the thunder recedes.
  iCrackWeight = 0.95
  iEchoWeight  = 1.05
  iOutputTrim  = 0.94
  aL     = tanh((aCrk1 * iCrackWeight + aCrk2 * 0.70 + aBoomL + aE1 * 0.65 + aE2 * iEchoWeight + aE3 * 0.60 \
            + aE4 * iEchoWeight + aE5 * 0.75 + aW1) * iStr) * iOutputTrim
  aR     = tanh((aCrk1 * 0.75 + aCrk2 * iCrackWeight + aBoomR + aE1 * iEchoWeight + aE2 * 0.65 \
            + aE3 * iEchoWeight + aE4 * 0.60 + aE5 * 1.00 + aW2) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemAirFlight(aAir:a, iPit:i, iOpen:i, iDet:i, iWh:i, kGust:k):a
  ; Wind: a moving squall and its Aeolian whistle.
  kWind = (170 + 880 * kGust + 520 * iOpen) * iPit
  aWind butterbp aAir, kWind, kWind * 0.72
  aWhistle mode aAir, (250 + 760 * kGust) * iPit, 28
  aRain butterhp aAir, 3600
  aBody = (aWind * 0.6 + aWhistle * 0.044 * iWh) * (0.35 + kGust) + aRain * iDet * 0.13
  xout(aBody)
endop

#endif
