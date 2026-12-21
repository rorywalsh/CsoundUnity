; SPDX-License-Identifier: MIT
; Fire (element 0). Flame, embers and blast.
#ifndef CSU_ELEMENTS_FIRE_UDO
#define CSU_ELEMENTS_FIRE_UDO ##

#ifndef CSU_ELEMENTS_AIR_UDO
#include "Air.udo"
#endif
#ifndef CSU_CORE_EXCITER_UDO
#include "../Core/Exciter.udo"
#endif

; -----------------------------------------------------------------------------
; ElemFireBed (Element 0)
; Asymmetric billowing flame-tongue convection + warm furnace roar + active-flare
; combustion hiss + optional sub-furnace weight.
; Returns `(aL, aR, kFlareL)` so callers can couple crackle rate to flame surges.
; -----------------------------------------------------------------------------
opcode ElemFireBed(kAmp:k, kTurb:k, kPit:k, kBrt:k, kWh:k, kSubW:k):(a, a, k)
  aN1 noise 1, 0
  aN2 noise 1, 0
  aN3 noise 1, 0

  kSlowL  rspline 0.22, 1.0, 0.22 + 0.55 * kTurb, 0.85 + 2.1 * kTurb
  kSlowL  = limit(kSlowL, 0.05, 1.0)
  kFlareL rspline 0.0, 1.0, 0.35 + 0.85 * kTurb, 1.4 + 2.8 * kTurb
  kFlareR rspline 0.0, 1.0, 0.38 + 0.85 * kTurb, 1.5 + 2.8 * kTurb
  kFlareL = limit(kFlareL, 0.0, 1.0)
  kFlareR = limit(kFlareR, 0.0, 1.0)
  kSwL    = 0.14 + 1.45 * (kFlareL ^ 2.2)
  kSwR    = 0.14 + 1.45 * (kFlareR ^ 2.2)

  aModL   butterhp butterlp(aN3, 14 + 24 * kTurb), 1.6
  aModR   butterhp butterlp(aN2, 16 + 25 * kTurb), 1.6
  aLapL   = (0.14 + 1.45 * abs(tanh(aModL * (24 + 26 * kTurb)))) * kSwL
  aLapR   = (0.14 + 1.45 * abs(tanh(aModR * (24 + 26 * kTurb)))) * kSwR

  ; Deep warm flame whoofing & convection roar
  kFLow   = limit((112 + 68 * kFlareL) * kPit, 48, 340)
  aSubL   butterhp butterlp(aN1 * aLapL, kFLow), 24
  aSubR   butterhp butterlp(aN2 * aLapR, kFLow * 1.07), 24

  ; Sweeping flame-tongue mid-band
  kFMid   = limit((220 + 360 * kBrt + 220 * kFlareL) * kPit, 120, 1600)
  aMidL   butterbp aN1 * aLapL, kFMid, kFMid * 0.72
  aMidR   butterbp aN2 * aLapR, kFMid * 1.08, kFMid * 0.72

  ; Crisp combustion hiss riding only on active flame gusts
  kFHiss  = limit((2200 + 3400 * kBrt) * kPit, 1000, sr * 0.38)
  aHissL  butterbp aN1 * (0.12 + 0.88 * (kFlareR ^ 1.8)), kFHiss, kFHiss * 0.75
  aHissR  butterbp aN2 * (0.12 + 0.88 * (kFlareL ^ 1.8)), kFHiss * 1.09, kFHiss * 0.75

  ; Furnace/magma throat resonance
  kFFurn  = limit((82 + 42 * kSlowL) * kPit, 40, 260)
  aFurL   mode aN1 * aLapL * 0.14 * kWh, kFFurn, 9
  aFurR   mode aN2 * aLapR * 0.14 * kWh, kFFurn * 1.12, 9

  kSubMul = 3.8 + 2.4 * limit(kSubW, 0, 1)
  ; [Design] Balance the roar and hiss before saturation. Use iOutputTrim for the final level.
  iFlameWeight   = 1.65
  iHissBase      = 0.24
  iHissBoost     = 0.32
  iFurnaceWeight = 2.2
  iDrive         = 1.14
  iOutputTrim    = 0.60
  aOutL   = tanh((aSubL * kSubMul + aMidL * iFlameWeight + aHissL * (iHissBase + iHissBoost * kBrt) \
            + aFurL * iFurnaceWeight) * iDrive) * iOutputTrim * kAmp
  aOutR   = tanh((aSubR * kSubMul + aMidR * iFlameWeight + aHissR * (iHissBase + iHissBoost * kBrt) \
            + aFurR * iFurnaceWeight) * iDrive) * iOutputTrim * kAmp
  xout(aOutL, aOutR, kFlareL)
endop

; Fire crackle pop: gas-pocket burst + woody ember snap
opcode ElemFireCrackleVoice(iAmpIn:i, iPit:i, iBrt:i):(a, a, i)
  iAmp  = iAmpIn * random:i(0.40, 1.0)
  iPan  random 0.10, 0.90
  iDur  random 0.009, 0.034
  iSnap random 0, 1

  aImp, aBip BipImpulse 2.7, 0.00018, 0.85
  aN    noise 1, 0
  aEnv  expseg 1, 0.0006, 0.44, max(0.004, iDur - 0.0006), 0.001
  iFc   = limit(random:i(1350, 7200) * (0.65 + 0.72 * iBrt) * iPit, 650, sr * 0.42)
  aPop  butterbp (aBip * 0.95 + aN * aEnv), iFc, iFc * 0.70
  ; Occasional crisp woody snap resonance (2.2..4.2 kHz, short Q=7)
  aWood = (iSnap < 0.35 ? mode(aBip * 0.85, limit(iFc * 0.72, 950, 4400), 7.5) : a(0))
  aOut  = tanh((aPop + aWood * 0.55) * iAmp * 2.7) * 0.42
  aL, aR pan2 aOut, iPan
  xout(aL, aR, iDur)
endop

opcode ElemFireSurge(aN1:a, aN2:a, iStr:i, iPit:i, iBrt:i, iAir:i):(a, a, i)
  ; Fire Flare: billowing combustion wave + Doppler AirDeparture flame whoosh
  iDur = 0.60
  kEnv expseg 0.01, 0.028, 1.0, 0.572, 0.002
  kFc  expseg limit(180 * iPit, 80, 900), 0.075, limit((1700 + 1800 * iBrt) * iPit, 600, 6500), 0.525, limit(190 * iPit, 85, 800)
  aSub butterlp aN1 * expseg(1, 0.04, 0.55, 0.30, 0.002), limit(160 * iPit, 80, 320)
  aW1, aW2 AirDeparture aN2, iDur, 0.018, limit((1150 + 1800 * iBrt) * iPit, 550, 4600), 0.14, 2.1, 6.5, 0.025, 0.42, 0.45 * iAir, 0.42, 0.58, 0.8
  iFlameWeight = 2.4
  iBassWeight  = 3.4
  iAirWeight   = 1.4
  iOutputTrim  = 0.72
  aL   = tanh((butterbp(aN1 * kEnv, kFc, kFc * 0.80) * iFlameWeight + aSub * iBassWeight \
            + aW1 * iAirWeight) * iStr) * iOutputTrim
  aR   = tanh((butterbp(aN2 * kEnv, kFc * 1.07, kFc * 0.80) * iFlameWeight + aSub * iBassWeight \
            + aW2 * iAirWeight) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemFireBurst(aN1:a, aN2:a, iStr:i, iPit:i, iAir:i):(a, a, i)
  ; Fireball Detonation: punchy sub-boom + Doppler expanding shockwave + roaring tail
  iDur  = 1.40
  kEnv  expseg 0.01, 0.010, 1.0, 0.18, 0.55, 1.21, 0.001
  kFc   expseg limit(2800 * iPit, 900, 6800), 0.16, limit(420 * iPit, 150, 1300), 1.24, limit(105 * iPit, 50, 300)
  aSubL butterhp butterlp(aN1 * expseg(1, 0.07, 0.65, 0.72, 0.002), limit(150 * iPit, 75, 320)), 24
  aSubR butterhp butterlp(aN2 * expseg(1, 0.07, 0.65, 0.72, 0.002), limit(160 * iPit, 75, 320)), 24
  aBoom mode mpulse(2.8, 0), limit(62 * iPit, 36, 150), 2.8
  aW1, aW2 AirDeparture aN2, iDur, 0.016, limit(2200 * iPit, 800, 5200), 0.12, 1.9, 6.0, 0.012, 0.85, 0.52 * iAir, 0.40, 0.60, 1.6
  iRoarWeight = 2.4
  iBassWeight = 4.5
  iBoomWeight = 0.95
  iAirWeight  = 1.4
  iOutputTrim = 0.84
  aL    = tanh((butterbp(aN1 * kEnv, kFc, kFc * 0.92) * iRoarWeight + aSubL * iBassWeight \
            + aBoom * iBoomWeight + aW1 * iAirWeight) * iStr) * iOutputTrim
  aR    = tanh((butterbp(aN2 * kEnv, kFc * 1.06, kFc * 0.92) * iRoarWeight + aSubR * iBassWeight \
            + aBoom * iBoomWeight + aW2 * iAirWeight) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemFireFlight(aAir:a, iPit:i, iOpen:i, iDet:i, iWh:i, kGust:k):a
  ; Fire: flame tongue, furnace throat and small ember snaps.
  iMid = (220 + 360 * iOpen) * iPit
  aFlame butterbp aAir, iMid + 220 * iPit * kGust, 0.72 * iMid
  aThroat mode aAir, max(48, 105 * iPit), 9
  aEmber dust2 1, (18 + 130 * iDet) * (0.5 + kGust)
  aCrackle butterbp aEmber, 2600 * iPit, 1800 * iPit
  aBody = (aFlame * 0.85 + aThroat * 0.024 * iWh * sqrt(iPit)) * (0.35 + kGust) + aCrackle * iDet
  xout(aBody)
endop

#endif
