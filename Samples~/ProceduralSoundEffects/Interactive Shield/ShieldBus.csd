<Cabbage>
{
    "widgets" : [
        { "type": "form", "caption": "Interactive Shield Bus", "size": {"width": 480, "height": 392} },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 17, "width": 456, "height": 20},
            "label"   : {"text": "Shield integrity"},
            "channels": [
                {
                    "id"   : "integrity",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 1, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "integrity"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 49, "width": 456, "height": 20},
            "label"   : {"text": "Energy field"},
            "channels": [
                {
                    "id"   : "energy",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.75, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "energy"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 81, "width": 456, "height": 20},
            "label"   : {"text": "Field coupling"},
            "channels": [
                {
                    "id"   : "coupling",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.65, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "coupling"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 113, "width": 456, "height": 20},
            "label"   : {"text": "Impact level"},
            "channels": [
                {
                    "id"   : "impactLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 5, "defaultValue": 2.6, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "impactLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 145, "width": 456, "height": 20},
            "label"   : {"text": "Break level"},
            "channels": [
                {
                    "id"   : "breakLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 3, "defaultValue": 1.4, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "breakLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 177, "width": 456, "height": 20},
            "label"   : {"text": "Energy level"},
            "channels": [
                {
                    "id"   : "energyLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 2.5, "defaultValue": 0.5, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "energyLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 209, "width": 456, "height": 20},
            "label"   : {"text": "Elemental level"},
            "channels": [
                {
                    "id"   : "elementalLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 2.5, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "elementalLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 241, "width": 456, "height": 20},
            "label"   : {"text": "Continuous scale"},
            "channels": [
                {
                    "id"   : "continuousScale",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 2.5, "defaultValue": 1, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "continuousScale"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 273, "width": 456, "height": 20},
            "label"   : {"text": "Discharge gate"},
            "channels": [
                {
                    "id"   : "dischargeGate",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "dischargeGate"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 305, "width": 456, "height": 20},
            "label"   : {"text": "Discharge gain"},
            "channels": [
                {
                    "id"   : "dischargeGain",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 5, "defaultValue": 3.2, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "dischargeGain"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 337, "width": 456, "height": 20},
            "label"   : {"text": "Output gain"},
            "channels": [
                {
                    "id"   : "outputGain",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1.5, "defaultValue": 0.95, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "outputGain"
        }
    ],
    "pluginId": "Shld"
}
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT
;
; Interactive Shield master bus: receives 4 stereo CsoundUnity generators via AudioInputRoutes
;   spin ch 0-1 (inch 1, 2): MaterialImpacts (physical hits while intact)
;   spin ch 2-3 (inch 3, 4): BreakingObjects (material fracture when integrity hits 0)
;   spin ch 4-5 (inch 5, 6): EnergyCharge    (continuous energy barrier + collapse discharge)
;   spin ch 6-7 (inch 7, 8): ElementalAura   (optional elemental aura + impact surge + burst)
;
; Performs real-time impact <-> energy cross-modulation (deflection flare), transient ducking
; (bypassed & boosted on discharge/elemental burst), low-integrity stress saturation,
; and shared master soft limiting.

ksmps = 32
nchnls = 2
nchnls_i = 8
0dbfs = 1

#include "../Shared/UDOs/Core/SoftLimit.udo"

instr 1
  ; Read routed stereo inputs from the four upstream CsoundUnity generators
  aImpL inch 1
  aImpR inch 2
  aBrkL inch 3
  aBrkR inch 4
  aEnL  inch 5
  aEnR  inch 6
  aElL  inch 7
  aElR  inch 8

  ; Idle auto-bypass when all 8 routed inputs are silent for >3.5 s (saves DSP & prevents denormals)
  kInPeak maxk abs(aImpL) + abs(aImpR) + abs(aBrkL) + abs(aBrkR) + abs(aEnL) + abs(aEnR) + abs(aElL) + abs(aElR), 1, 1
  kTailSec init 3.5
  if kInPeak > 1e-6 then
    kTailSec = 3.5
  elseif kTailSec > 0 then
    kTailSec = max(0, kTailSec - 1 / kr)
  endif
  if kTailSec <= 0 then
    out a(0), a(0)
    kgoto IdleBus
  endif

  ; Control channels smoothed at k-rate
  kIntRaw  chnget "integrity"
  kEnRaw   chnget "energy"
  kCoupRaw chnget "coupling"
  kImpRaw  chnget "impactLevel"
  kBrkRaw  chnget "breakLevel"
  kEnLRaw  chnget "energyLevel"
  kElLRaw  chnget "elementalLevel"
  kContRaw chnget "continuousScale"
  kDisRaw  chnget "dischargeGate"
  kDisGRaw chnget "dischargeGain"
  kOutRaw  chnget "outputGain"

  kIntegrity portk limit(kIntRaw, 0, 1), 0.025, 1
  kEnergy    portk limit(kEnRaw, 0, 1), 0.025, 0.75
  kCoupling  portk limit(kCoupRaw, 0, 1), 0.025, 0.65
  kImpLvl    portk limit(kImpRaw, 0, 5), 0.025, 2.6
  kBrkLvl    portk limit(kBrkRaw, 0, 3), 0.025, 1.4
  kEnRecipe  portk limit(kEnLRaw, 0, 2.5), 0.025, 0.50
  kElRecipe  portk limit(kElLRaw, 0, 2.5), 0.025, 0.00
  kContScale portk limit(kContRaw, 0, 2.5), 0.025, 1
  kDisGate   portk limit(kDisRaw, 0, 1), 0.010, 0
  kDisGain   portk limit(kDisGRaw, 0, 5), 0.025, 3.2
  kOutGain   portk limit(kOutRaw, 0, 1.5), 0.025, 0.95

  ; energyLevel and elementalLevel carry the balance the preset was authored with, and
  ; continuousScale moves the pair together: the proportion between the energy hum and the
  ; elemental bed belongs to the recipe and holds over the whole range of the control.
  kEnLvl     = kEnRecipe * kContScale
  kElLvl     = kElRecipe * kContScale

  ; Apply per-preset impact/break scaling before envelope followers so coupling stays uniform
  aImpScL = aImpL * kImpLvl
  aImpScR = aImpR * kImpLvl
  aBrkScL = aBrkL * kBrkLvl
  aBrkScR = aBrkR * kBrkLvl

  ; Fast-attack envelope followers on scaled physical impact and break signals
  aImpMono = (abs(aImpScL) + abs(aImpScR)) * 0.5
  aBrkMono = (abs(aBrkScL) + abs(aBrkScR)) * 0.5
  aImpEnv  follow2 aImpMono, 0.002, 0.095
  aBrkEnv  follow2 aBrkMono, 0.003, 0.220
  aImpEnv  = limit(aImpEnv * 3.0, 0, 1.4)
  aBrkEnv  = limit(aBrkEnv * 2.8, 0, 1.4)

  ; 1. Grit increases continuously as integrity falls, with a stronger effect near collapse.
  kStress  = limit(1 - kIntegrity, 0, 1) ^ 1.6
  aImpDrvL = tanh(aImpScL * (1 + 2.0 * kStress)) / (1 + 0.55 * kStress)
  aImpDrvR = tanh(aImpScR * (1 + 2.0 * kStress)) / (1 + 0.55 * kStress)
  kStressF = limit(2200 + 1600 * (1 - kIntegrity), 1200, sr * 0.38)
  aCrackL  butterbp aImpDrvL * kStress, kStressF, kStressF * 0.35
  aCrackR  butterbp aImpDrvR * kStress, kStressF * 1.06, kStressF * 0.35
  aImpOutL = aImpDrvL + aCrackL * 0.42
  aImpOutR = aImpDrvR + aCrackR * 0.42

  ; 2. Impact <-> Energy cross-modulation ("deflection flare")
  aEnNormL     = aEnL * kEnLvl
  aEnNormR     = aEnR * kEnLvl
  kFieldActive = kCoupling * limit(kEnergy * 1.25, 0, 1)
  kFlareFreq   = limit(1100 + 3000 * kEnergy, 600, sr * 0.38)
  aRingL       butterbp (aImpScL * aEnNormL) * 8.5, kFlareFreq, kFlareFreq * 0.85
  aRingR       butterbp (aImpScR * aEnNormR) * 8.5, kFlareFreq * 1.08, kFlareFreq * 0.85
  aEnSparkL    butterhp aEnNormL * aImpEnv, 1500
  aEnSparkR    butterhp aEnNormR * aImpEnv, 1650
  aFlareL      = (aRingL * 0.90 + aEnSparkL * 1.65) * kFieldActive
  aFlareR      = (aRingR * 0.90 + aEnSparkR * 1.65) * kFieldActive

  ; 3. Transient ducking for the continuous hum & elemental bed (bypassed during Discharge / Burst)
  aDuckRaw = 1 / (1 + aImpEnv * 0.65 * kCoupling + aBrkEnv * 1.35)
  aDuck    = aDuckRaw + (1 - aDuckRaw) * kDisGate
  kEnGain  = kEnLvl + (max(kEnLvl, kDisGain) - kEnLvl) * kDisGate
  aEnOutL  = aEnL * aDuck * kEnGain
  aEnOutR  = aEnR * aDuck * kEnGain

  ; Elemental layer: gently ducks on hits so impacts stay punchy, boosts cleanly on Elemental Burst
  aElDuck  = 1 / (1 + aImpEnv * 0.35 + aBrkEnv * 0.55)
  aElDuck  = aElDuck + (1 - aElDuck) * kDisGate
  kElGain  = kElLvl * (1 + 0.65 * kDisGate)
  aElOutL  = aElL * aElDuck * kElGain
  aElOutR  = aElR * aElDuck * kElGain

  ; 4. Sum the dry layers
  aDryL = aImpOutL + aBrkScL + aEnOutL + aElOutL + aFlareL
  aDryR = aImpOutR + aBrkScR + aEnOutR + aElOutR + aFlareR
  ; 5. Shared master soft limiter (DC block + smooth ceiling at 0.94 + click-free idle fade)
  kGateFade = limit(kTailSec * 4.0, 0, 1)
  aOutL, aOutR = SoftLimitPair(aDryL * kOutGain * kGateFade, aDryR * kOutGain * kGateFade, 0.94)
  out aOutL, aOutR
IdleBus:
endin
; Called only when replacing the active preset in a showcase panel.
instr 97
    turnoff3 1
    turnoff2i 1, 0, 0
    schedule 1, 0, -1
endin
</CsInstruments>
<CsScore>
i 1 0 z
</CsScore>
</CsoundSynthesizer>
