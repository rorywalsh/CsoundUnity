<Cabbage>
{
    "widgets" : [
        { "type": "form", "caption": "Elemental Aura", "size": {"width": 480, "height": 488} },
        {
            "type"    : "comboBox",
            "bounds"  : {"left": 12, "top": 12, "width": 456, "height": 30},
            "items"   : ["Fire", "Ice", "Water", "Wind", "Earth", "Arcane"],
            "channels": [
                { "id": "element", "event": "valueChanged", "range": {"defaultValue": 0} }
            ],
            "caption" : "Element",
            "id"      : "element"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 49, "width": 456, "height": 20},
            "label"   : {"text": "Intensity"},
            "channels": [
                {
                    "id"   : "intensity",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.72, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "intensity"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 81, "width": 456, "height": 20},
            "label"   : {"text": "Turbulence"},
            "channels": [
                {
                    "id"   : "turbulence",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.55, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "turbulence"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 113, "width": 456, "height": 20},
            "label"   : {"text": "Detail density"},
            "channels": [
                {
                    "id"   : "detail",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.6, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "detail"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 145, "width": 456, "height": 20},
            "label"   : {"text": "Pitch scale"},
            "channels": [
                {
                    "id"   : "pitch",
                    "event": "valueChanged",
                    "range": {"min": 0.4, "max": 2.5, "defaultValue": 1, "skew": 0.7, "increment": 0.01}
                }
            ],
            "id"      : "pitch"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 177, "width": 456, "height": 20},
            "label"   : {"text": "Brightness"},
            "channels": [
                {
                    "id"   : "brightness",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.55, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "brightness"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 209, "width": 456, "height": 20},
            "label"   : {"text": "Resonance / Tone"},
            "channels": [
                {
                    "id"   : "whistle",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.5, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "whistle"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 273, "width": 456, "height": 20},
            "label"   : {"text": "Output gain"},
            "channels": [
                {
                    "id"   : "outputGain",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1.5, "defaultValue": 0.85, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "outputGain"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 305, "width": 456, "height": 20},
            "label"   : {"text": "Orbit motion & width"},
            "channels": [
                {
                    "id"   : "motion",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.5, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "motion"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 337, "width": 456, "height": 20},
            "label"   : {"text": "Sub-bass weight"},
            "channels": [
                {
                    "id"   : "subWeight",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.35, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "subWeight"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 369, "width": 456, "height": 20},
            "label"   : {"text": "Surge / burst air shock"},
            "channels": [
                {
                    "id"   : "surgeAir",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.55, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "surgeAir"
        }
    ],
    "pluginId": "Elem"
}
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT
; =============================================================================
; ElementalAura.csd — Modular Elemental Aura & Spell FX Host (Csound 7)
; =============================================================================
; Shared/UDOs/ElementalAura.udo exposes beds, particles and the two Bursts.udo voices.
; Elements:
;   0 = Fire   | 1 = Ice | 2 = Water | 3 = Wind | 4 = Earth | 5 = Arcane
;
; One-shot events:
;   i 20 0 1 <element(0..5)> <strength> [destination(0..16)]  -> Surge
;   i 21 0 1 <element(0..5)> <strength> [destination(0..16)] [pitch] [brightness]  -> Burst
;   Surge limits strength to 0.1..1.2 and Burst to 0.15..1.2.
;   Non-positive input selects the default strength (0.8 for Surge, 1 for Burst).
; =============================================================================

ksmps = 32
nchnls = 2
0dbfs = 1
seed 0

#include "../Shared/UDOs/ElementalAura.udo"

gaDryL  init 0
gaDryR  init 0
giAuraSlots   = 16
gaAura[] init giAuraSlots

giBedRows     = 8
giBedCols     = 7
giMaxBurstDur = 2.65
gkBed[][] init giBedRows, giBedCols
gkBedGen[] init giBedRows
; A stopped bed keeps its emitter through the release, but its row is reusable immediately.
gkBedRelease[] init giAuraSlots
giBedReleaseSeconds = 0.040

; Timing & capacity contract published once at init time (instr 0) so C#
; pools (ElementalAuraVoices) read slot count, bed capacity and max burst tail
; via GetChannel() at startup instead of duplicating hardcoded constants.
chnset giAuraSlots,   "auraSlots"
chnset giBedRows,     "bedRows"
chnset giMaxBurstDur, "maxBurstDur"

; Allow 1 panel bed + 8 active beds + up to 8 fading-out previous beds during rapid reassignment.
maxalloc 10, 17
maxalloc 11, 64
maxalloc 12, 64
maxalloc 20, 12
maxalloc 21, 16
maxalloc 30, 80
maxalloc 31, 140
maxalloc 32, 28
maxalloc 33, 140
maxalloc 34, 96
maxalloc 35, 72
maxalloc 36, 12

; --- Cached control channels ---
gkElement    init 0
gkIntensity  init 0.72
gkTurbulence init 0.55
gkDetail     init 0.60
gkPitch      init 1.0
gkBrightness init 0.55
gkWhistle    init 0.50
gkOutGain    init 0.85
gkMotion     init 0.50
gkSubWeight  init 0.35
gkSurgeAir   init 0.55
gkBedGain    init 1
gaBurstGain init 1

; Routes stereo output to either main 2D mix (`iDest == 0`) or one of 16 mono
; spatial emitter buses (`aura_1..aura_16`). Any room is downstream, in the scene.
; Only instr 10 tags its particles as bed voices. The same instruments also play
; the transients of a surge or burst, which must keep their level when the bed fades.
opcode AuraOut(aL:a, aR:a, iDest:i, iBed:i):void
  if iBed > 0 then
    kGain = gkBedGain
    if iDest > 0 && iDest <= giAuraSlots then
      ; A particle can outlive its emitter lease. Its release cannot reopen
      ; when another bed starts on the same output.
      kRelease init 1
      kRelease = min(kRelease, gkBedRelease[iDest - 1])
      kGain *= kRelease
    endif
    aL *= kGain
    aR *= kGain
  elseif iDest > 0 then
    aL *= gaBurstGain
    aR *= gaBurstGain
  endif
  if iDest > 0 && iDest <= giAuraSlots then
    gaAura[iDest - 1] = gaAura[iDest - 1] + (aL + aR) * 0.5
  else
    vincr gaDryL, aL
    vincr gaDryR, aR
  endif
endop

instr 1
  gaBurstGain SpatialMuteGain chnget:k("burstMute")

  kElRaw       chnget "element"
  gkElement    = limit(round(kElRaw), 0, 5)
  kBedDb       chnget "bedGainDb"
  gkBedGain    portk (kBedDb <= -60 ? 0 : ampdb(min(kBedDb, 0))), 0.012, 1
  kAuraMute    chnget "auraMute"
  ; Read the host's starting level so a silent 3D panel never spawns stereo particles.
  iPanelIntensity limit chnget:i("intensity"), 0, 1
  gkIntensity  portk limit(chnget:k("intensity"), 0, 1) * (1 - limit(kAuraMute, 0, 1)), 0.030, iPanelIntensity
  gkTurbulence portk limit(chnget:k("turbulence"), 0, 1), 0.035, 0.55
  gkDetail     portk limit(chnget:k("detail"), 0, 1), 0.035, 0.60
  gkPitch      portk limit(chnget:k("pitch"), 0.4, 2.5), 0.035, 1.0
  gkBrightness portk limit(chnget:k("brightness"), 0, 1), 0.035, 0.55
  gkWhistle    portk limit(chnget:k("whistle"), 0, 1), 0.035, 0.50
  gkOutGain    portk limit(chnget:k("outputGain"), 0, 1.5), 0.030, 0.85

  ; The host resets these optional channels before applying a preset.
  kMotRaw      chnget "motion"
  kSubRaw      chnget "subWeight"
  kAirRaw      chnget "surgeAir"
  gkMotion     portk limit(kMotRaw, 0, 1), 0.040, 0.50
  gkSubWeight  portk limit(kSubRaw, 0, 1), 0.040, 0.35
  gkSurgeAir   portk limit(kAirRaw, 0, 1), 0.040, 0.55
endin

; Write at init time. In the performance pass instr 10 runs before 11 and 12,
; so a k-rate assignment would expose the previous row for one audio block.
; --- Multi-actor bed parameter writer (p4=actor 1..8, p5=col 0..6, p6=val) ---
instr 11
  iRow = limit(int(p4), 1, giBedRows) - 1
  iCol = limit(int(p5), 0, giBedCols - 1)
  gkBed[iRow][iCol] init p6
  turnoff
endin

; --- Bed generation writer (p4=row 1..8, p5=gen) ---
; Bumping a row's generation retires any previous instr 10 on that row cleanly
; (40 ms fade-out without reading newly written row parameters) while allowing
; an active bed whose intensity was muted to 0 via ChangeBed to stay alive.
instr 12
  iRow = limit(int(p4), 1, giBedRows) - 1
  gkBedGen[iRow] init int(p5)
  turnoff
endin

; --- Continuous elemental bed & stochastic particle scheduler ---
; p4 = spatial dest (0 = 2D stereo mix, 1..16 = aura_N)
; p5 = actor row (0 = live UI sliders, 1..giBedRows = gkBed row)
; p6 = optional generation token (distinguishes StopBed from reversible mute)
; p7..p11 = the row's turbulence, detail, pitch, brightness and whistle, where their
;        portamento starts. Intensity is not among them: it starts at zero, and that
;        is what fades the bed in.
instr 10
  iNargs pcount
  iDest  = (iNargs >= 4 ? limit(int(p4), 0, giAuraSlots) : 0)
  iId    = (iNargs >= 5 ? limit(int(p5), 0, giBedRows) : 0)
  iGen   = (iNargs >= 6 ? int(p6) : 0)
  ; Start the filters at the caster's timbre. Only intensity should rise from zero.
  iTurb0 = (iNargs >= 7  ? limit(p7, 0, 1)      : 0.55)
  iDet0  = (iNargs >= 8  ? limit(p8, 0, 1)      : 0.60)
  iPit0  = (iNargs >= 9  ? limit(p9, 0.4, 2.5)  : 1.0)
  iBrt0  = (iNargs >= 10 ? limit(p10, 0, 1)     : 0.55)
  iWh0   = (iNargs >= 11 ? limit(p11, 0, 1)     : 0.50)

  kStopFade init 1
  if iId > 0 then
    kStopped = (iGen > 0 && gkBedGen[iId - 1] != iGen ? 1 : 0)
    if kStopped > 0.5 then
      kStopFade -= 1 / (kr * giBedReleaseSeconds)
      if kStopFade < 0.0001 then
        kStopFade = 0
      endif
      kTargetIntensity = 0
    else
      ; The row can already belong to another caster while this voice fades.
      ; Keep the last element and smoothed timbre for the entire release.
      kTargetIntensity = limit(gkBed[iId - 1][0], 0, 1)
      kEl   = limit(int(gkBed[iId - 1][1]), 0, 5)
      kTurb portk limit(gkBed[iId - 1][2], 0, 1), 0.035, iTurb0
      kDet  portk limit(gkBed[iId - 1][3], 0, 1), 0.035, iDet0
      kPit  portk limit(gkBed[iId - 1][4], 0.4, 2.5), 0.035, iPit0
      kBrt  portk limit(gkBed[iId - 1][5], 0, 1), 0.035, iBrt0
      kWh   portk limit(gkBed[iId - 1][6], 0, 1), 0.035, iWh0
    endif
    kInt portk kTargetIntensity, 0.030

    ; [Design] Fade in each spatial bed and its particles together. Bursts have their own attack.
    iBedAttackSeconds = 0.12
    kStart linseg 0, iBedAttackSeconds, 1
    kInt *= kStart * kStart * (3 - 2 * kStart)
  else
    if chnget:k("auraMute") > 0.5 then
      kgoto Idle
    endif
    kInt  = gkIntensity
    kEl   = gkElement
    kTurb = gkTurbulence
    kDet  = gkDetail
    kPit  = gkPitch
    kBrt  = gkBrightness
    kWh   = gkWhistle
  endif

  if iDest > 0 then
    gkBedRelease[iDest - 1] = kStopFade
  endif
  if kStopFade == 0 then
    turnoff
    kgoto Idle
  endif

  ; A generation token lets ChangeBed wake a muted bed. Untracked beds
  ; retire after 0.4 seconds of silence.
  kQuiet init 0
  kQuiet = (iId > 0 && iGen == 0 && kInt < 0.001 ? kQuiet + 1 / kr : 0)
  if kQuiet > 0.4 then
    turnoff
  endif
  if kInt < 0.001 then
    kgoto Idle
  endif

  ; Spatial voices share their release with particles in AuraOut.
  kAmp      = (kInt ^ 0.85) * (iDest == 0 ? kStopFade : 1)
  kMot      = gkMotion
  kSubW     = gkSubWeight
  aOutL     = 0
  aOutR     = 0

  if kEl == 0 then
    aOutL, aOutR, kFlareL ElemFireBed kAmp, kTurb, kPit, kBrt, kWh, kSubW
    kCrkRate  = (5 + 52 * kDet) * (0.45 + 0.85 * kInt) * (0.35 + 1.35 * kFlareL)
    kCrkTrig  dust 1, kCrkRate
    if kCrkTrig > 0 && kDet > 0.02 then
      schedkwhen 1, 0, 80, 30, 0, 0.042, kInt * (0.65 + 0.70 * kDet), kPit, kBrt, iDest, 1
    endif
    if kPit < 0.70 && kWh > 0.60 then
      kMagTrig dust 1, (1.2 + 5.5 * kDet) * kInt
      if kMagTrig > 0 then
        schedkwhen 1, 0, 24, 33, 0, 0.14, kInt * 0.85, 0.34 * kPit, 0.12, 0.18, 0.35, iDest, 1
      endif
    endif

  elseif kEl == 1 then
    aOutL, aOutR, kFrostSw1 ElemIceBed kAmp, kTurb, kPit, kBrt, kWh, kMot, kSubW
    kDet2     = kDet * kDet
    kMoteRate = (3.5 + 28 * kDet + 110 * kDet2) * (0.35 + 0.80 * kInt) * (0.45 + 0.95 * kFrostSw1)
    kMoteTrig dust 1, kMoteRate
    if kMoteTrig > 0 && kDet > 0.02 then
      schedkwhen 1, 0, 140, 31, 0, 0.26, kInt * (0.68 + 0.65 * kDet), kPit, kBrt, kDet, iDest, 1
    endif
    kCreakRate = (0.5 + 5.6 * kTurb * (0.35 + 0.65 * kDet)) * kInt
    kCreakTrig dust 1, kCreakRate
    if kCreakTrig > 0 && kTurb > 0.08 then
      schedkwhen 1, 0, 28, 32, 0, 0.28, kInt * (0.85 + 0.45 * kTurb), kPit, kBrt, iDest, 1
    endif

  elseif kEl == 2 then
    aOutL, aOutR, kEddyL ElemWaterBed kAmp, kTurb, kPit, kBrt, kSubW
    kDet2     = kDet * kDet
    kBubRate  = (2.5 + 28 * kDet + 92 * kDet2) * (0.45 + 0.85 * kInt) * (0.55 + 0.85 * kEddyL)
    kBubTrig  dust 1, kBubRate
    if kBubTrig > 0 && kDet > 0.02 then
      schedkwhen 1, 0, 140, 33, 0, 0.11, kInt * (0.36 + 0.92 * kDet), kPit, kBrt, kWh, kDet, iDest, 1
    endif

  elseif kEl == 3 then
    aOutL, aOutR ElemWindBed kAmp, kTurb, kDet, kPit, kBrt, kWh, kMot, kSubW
    kThRate   = limit((kDet - 0.30) * 1.25, 0, 1) * (0.55 + 0.95 * kTurb)
    kThTrig   dust 1, kThRate
    if kThTrig > 0 && kDet > 0.35 then
      schedkwhen 1, 0, 12, 36, 0, 2.2, kInt * (0.65 + 0.60 * kDet), kPit, iDest, 1
    endif

  elseif kEl == 4 then
    aOutL, aOutR, kQEnvL ElemEarthBed kAmp, kTurb, kPit, kBrt, kWh, kSubW
    kDet2     = kDet * kDet
    kGritRate = (2.5 + 26 * kDet + 66 * kDet2) * (0.40 + 0.85 * kInt) * (0.35 + 1.30 * kQEnvL)
    kGritTrig dust 1, kGritRate
    if kGritTrig > 0 && kDet > 0.02 then
      schedkwhen 1, 0, 96, 34, 0, 0.068, kInt * (0.65 + 0.70 * kDet), kPit, kBrt, kDet, iDest, 1
    endif

  else
    aOutL, aOutR, kBr5 ElemArcaneBed kAmp, kTurb, kPit, kBrt, kWh, kMot, kSubW
    kDet2     = kDet * kDet
    kAstRate  = (1.4 + 12 * kDet + 16 * kDet2) * (0.38 + 0.85 * kInt) * (0.55 + 0.85 * kBr5)
    kAstTrig  dust 1, kAstRate
    if kAstTrig > 0 && kDet > 0.02 then
      schedkwhen 1, 0, 72, 35, 0, 2.8, kInt * (0.52 + 0.75 * kDet), kPit, kBrt, kTurb, kWh, iDest, 1
    endif
  endif

  AuraOut aOutL, aOutR, iDest, 1

Idle:
endin

; --- Stochastic micro-particle hosts (instr 30..36) ---
instr 30
  iNargs pcount
  iDest  = (iNargs >= 7 ? limit(int(p7), 0, giAuraSlots) : 0)
  aL, aR, iDur ElemFireCrackleVoice p4, p5, p6
  p3 = iDur
  AuraOut aL, aR, iDest, (iNargs > 7 ? p8 : 0)
endin

instr 31
  iNargs pcount
  iDest  = (iNargs >= 8 ? limit(int(p8), 0, giAuraSlots) : 0)
  iDet   = (iNargs >= 7 ? p7 : 0.6)
  aL, aR, iDur ElemIceMoteVoice p4, p5, p6, iDet
  p3 = iDur
  AuraOut aL, aR, iDest, (iNargs > 8 ? p9 : 0)
endin

instr 32
  iNargs pcount
  iDest  = (iNargs >= 7 ? limit(int(p7), 0, giAuraSlots) : 0)
  aL, aR, iDur ElemIceCreakVoice p4, p5, p6
  p3 = iDur
  AuraOut aL, aR, iDest, (iNargs > 7 ? p8 : 0)
endin

instr 33
  iNargs pcount
  iDest  = (iNargs >= 9 ? limit(int(p9), 0, giAuraSlots) : 0)
  iDet   = (iNargs >= 8 ? p8 : 0.6)
  aL, aR, iDur ElemWaterBubbleVoice p4, p5, p6, p7, iDet
  p3 = iDur
  AuraOut aL, aR, iDest, (iNargs > 9 ? p10 : 0)
endin

instr 34
  iNargs pcount
  iDest  = (iNargs >= 8 ? limit(int(p8), 0, giAuraSlots) : 0)
  iDet   = (iNargs >= 7 ? p7 : 0.6)
  aL, aR, iDur ElemEarthGritVoice p4, p5, p6, iDet
  p3 = iDur
  AuraOut aL, aR, iDest, (iNargs > 8 ? p9 : 0)
endin

instr 35
  iNargs pcount
  iDest  = (iNargs >= 9 ? limit(int(p9), 0, giAuraSlots) : 0)
  iTurb  = (iNargs >= 7 ? p7 : 0.45)
  iWh    = (iNargs >= 8 ? p8 : 0.50)
  aL, aR, iDur ElemArcaneParticleVoice p4, p5, p6, iTurb, iWh
  p3 = iDur
  AuraOut aL, aR, iDest, (iNargs > 9 ? p10 : 0)
endin

instr 36
  iNargs pcount
  iDest  = (iNargs >= 6 ? limit(int(p6), 0, giAuraSlots) : 0)
  aL, aR, iDur ElemThunderRumbleVoice p4, p5
  p3 = iDur
  AuraOut aL, aR, iDest, (iNargs > 6 ? p7 : 0)
endin

; --- One-shot Elemental Surge / Impact Flare (instr 20) ---
instr 20
  pset 20, 0, 1, 0, 0.8, 0
  iDest  = limit(int(p6), 0, giAuraSlots)
  iEl    = limit(int(round(p4)), 0, 5)
  iStr   = limit((p5 <= 0 ? 0.8 : p5), 0.1, 1.2)
  iPit   = i(gkPitch)
  iBrt   = i(gkBrightness)
  iAir   = i(gkSurgeAir)

  aL, aR, iDur ElemSurgeVoice iEl, iStr, iPit, iBrt, iAir
  p3 = iDur

  if iEl == 0 then
    iK = 0
    until iK >= 8 do
      schedule 30, random:i(0.008, 0.34), 0.034, iStr * 1.05, iPit, iBrt, iDest, 0
      iK += 1
    od
  elseif iEl == 1 then
    schedule 32, 0.0, 0.22, iStr * 1.15, iPit, iBrt, iDest, 0
    iK = 0
    until iK >= 14 do
      schedule 31, random:i(0.005, 0.30), 0.28, iStr * 1.05, iPit, iBrt, 0.85, iDest, 0
      iK += 1
    od
  elseif iEl == 2 then
    iK = 0
    until iK >= 18 do
      schedule 33, random:i(0.01, 0.42), 0.09, iStr * 1.05, iPit, iBrt, 0.72, 0.82, iDest, 0
      iK += 1
    od
  elseif iEl == 4 then
    iK = 0
    until iK >= 16 do
      schedule 34, random:i(0.01, 0.42), 0.055, iStr * 1.15, iPit, iBrt, 0.75, iDest, 0
      iK += 1
    od
  elseif iEl == 5 then
    iWh = i(gkWhistle)
    iK  = 0
    until iK >= 8 do
      schedule 35, random:i(0.005, 0.32), 1.6, iStr * 0.95, iPit, iBrt, 0.6, iWh, iDest, 0
      iK += 1
    od
  endif

  AuraOut aL, aR, iDest, 0
endin

; --- One-shot Elemental Burst / Collapse / Thunderclap (instr 21) ---
; p4=element (0..5), p5=strength (0..1), [p6=dest (0..16)], [p7=pitchScale], [p8=brightness]
instr 21
  pset 21, 0, 1, 0, 1, 0, -1, -1
  iDest  = limit(int(p6), 0, giAuraSlots)
  iEl    = limit(int(round(p4)), 0, 5)
  iStr   = limit((p5 <= 0 ? 1.0 : p5), 0.15, 1.2)
  iPit   = (p7 > 0.01 ? limit(p7, 0.4, 2.5) : i(gkPitch))
  iBrt   = (p8 >= 0   ? limit(p8, 0.0, 1.0) : i(gkBrightness))
  iAir   = i(gkSurgeAir)

  aL, aR, iDur ElemBurstVoice iEl, iStr, iPit, iBrt, iAir
  p3 = iDur

  if iEl == 0 then
    iK = 0
    until iK >= 16 do
      schedule 30, random:i(0.015, 0.92), 0.036, iStr * 1.15, iPit, iBrt, iDest, 0
      iK += 1
    od
  elseif iEl == 1 then
    schedule 32, 0.00, 0.26, iStr * 1.25, iPit, iBrt, iDest, 0
    schedule 32, 0.06, 0.22, iStr * 1.00, iPit * 1.22, iBrt, iDest, 0
    iK = 0
    until iK >= 26 do
      schedule 31, random:i(0.01, 0.88), 0.32, iStr * 1.10, iPit, iBrt, 0.90, iDest, 0
      iK += 1
    od
  elseif iEl == 2 then
    iK = 0
    until iK >= 34 do
      schedule 33, random:i(0.015, 1.12), 0.10, iStr * 1.10, iPit, iBrt, 0.82, 0.86, iDest, 0
      iK += 1
    od
  elseif iEl == 4 then
    iK = 0
    until iK >= 30 do
      schedule 34, random:i(0.015, 1.18), 0.065, iStr * 1.25, iPit, iBrt, 0.85, iDest, 0
      iK += 1
    od
  elseif iEl == 5 then
    iWh = i(gkWhistle)
    iK  = 0
    until iK >= 14 do
      schedule 35, random:i(0.02, 0.82), 1.8, iStr * 1.05, iPit, iBrt, 0.7, iWh, iDest, 0
      iK += 1
    od
  endif

  AuraOut aL, aR, iDest, 0
endin

; --- Master mixer and 16 spatial dry channels ---
instr 99
  aOutL, aOutR, kGateFade ElemMasterReturn gaDryL, gaDryR, gkOutGain, gkIntensity
  out aOutL, aOutR

  ; Explicit named channels (host parses these literals from CSD text).
  ; Note: dry spatial emitters use gkOutGain directly, not kGateFade, which gates the 2D master only.
  aEmit = Saturate(gaAura[0]  * gkOutGain, 0.94)
  chnset aEmit, "aura_1"
  aEmit = Saturate(gaAura[1]  * gkOutGain, 0.94)
  chnset aEmit, "aura_2"
  aEmit = Saturate(gaAura[2]  * gkOutGain, 0.94)
  chnset aEmit, "aura_3"
  aEmit = Saturate(gaAura[3]  * gkOutGain, 0.94)
  chnset aEmit, "aura_4"
  aEmit = Saturate(gaAura[4]  * gkOutGain, 0.94)
  chnset aEmit, "aura_5"
  aEmit = Saturate(gaAura[5]  * gkOutGain, 0.94)
  chnset aEmit, "aura_6"
  aEmit = Saturate(gaAura[6]  * gkOutGain, 0.94)
  chnset aEmit, "aura_7"
  aEmit = Saturate(gaAura[7]  * gkOutGain, 0.94)
  chnset aEmit, "aura_8"
  aEmit = Saturate(gaAura[8]  * gkOutGain, 0.94)
  chnset aEmit, "aura_9"
  aEmit = Saturate(gaAura[9]  * gkOutGain, 0.94)
  chnset aEmit, "aura_10"
  aEmit = Saturate(gaAura[10] * gkOutGain, 0.94)
  chnset aEmit, "aura_11"
  aEmit = Saturate(gaAura[11] * gkOutGain, 0.94)
  chnset aEmit, "aura_12"
  aEmit = Saturate(gaAura[12] * gkOutGain, 0.94)
  chnset aEmit, "aura_13"
  aEmit = Saturate(gaAura[13] * gkOutGain, 0.94)
  chnset aEmit, "aura_14"
  aEmit = Saturate(gaAura[14] * gkOutGain, 0.94)
  chnset aEmit, "aura_15"
  aEmit = Saturate(gaAura[15] * gkOutGain, 0.94)
  chnset aEmit, "aura_16"

  clear gaDryL, gaDryR
  clear gaAura
endin

; --- Clean preset switch / panic reset ---
instr 97
  pset 97, 0, 0.001, 0
  turnoff3 10
  turnoff2i 10, 0, 0
  turnoff3 20
  turnoff2i 20, 0, 0
  turnoff3 21
  turnoff2i 21, 0, 0
  turnoff3 30
  turnoff2i 30, 0, 0
  turnoff3 31
  turnoff2i 31, 0, 0
  turnoff3 32
  turnoff2i 32, 0, 0
  turnoff3 33
  turnoff2i 33, 0, 0
  turnoff3 34
  turnoff2i 34, 0, 0
  turnoff3 35
  turnoff2i 35, 0, 0
  turnoff3 36
  turnoff2i 36, 0, 0
  turnoff3 99
  turnoff2i 99, 0, 0
  clear gaDryL, gaDryR
  clear gaAura
  schedule 10, 0, -1, 0, 0, 0, 0.55, 0.60, 1, 0.55, 0.50
  schedule 99, 0, -1
  ; Optional request ID. Acknowledge at k-rate, after turnoff3 has cleared pending notes.
  chnset k(p4), "presetResetDone"
  turnoff
endin
</CsInstruments>
<CsScore>
i 1  0 z
i 10 0 z 0 0 0 0.55 0.60 1 0.55 0.50
i 99 0 z
</CsScore>
</CsoundSynthesizer>
