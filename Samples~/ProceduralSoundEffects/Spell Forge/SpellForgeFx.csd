<Cabbage>
{
    "widgets" : [
        { "type": "form", "caption": "Spell Forge Effects", "size": {"width": 360, "height": 56} },
        {
            "type"    : "label",
            "bounds"  : {"left": 12, "top": 12, "width": 336, "height": 32},
            "label"   : {"text": "Cast sweep (instr 10) and critical detonation accent (instr 11)"},
            "channels": [ {"id": "label1", "event": "valueChanged"} ],
            "id"      : "label1"
        }
    ],
    "pluginId": "SpFg"
}
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT
; =============================================================================
; SpellForgeFx.csd: the two sounds that belong to the cast itself (Csound 7)
; =============================================================================
; The sweep of the throw and the accent under a critical detonation belong to
; the spell rather than to any of the four engines, so they have an instance of
; their own. It plays to the 2D mix like every other instance in the scene, the
; room comes from the AudioReverbFilter on the AudioListener, and SpellPlayer.cs
; ducks the charge and the aura around instr 11 from Unity.
; =============================================================================

ksmps = 32
nchnls = 2
0dbfs = 1

#include "../Shared/UDOs/Core/SoftLimit.udo"

gaFxL init 0
gaFxR init 0

; Sweep the noise band past the listener, with the highest frequency near closest approach.
; p4 is cast power, p5 is sweep direction (-1 or 1).
instr 10
  iPower = limit(p4, 0, 1)
  iDir = (p5 < 0 ? -1 : 1)
  kCentre expseg 420, p3 * 0.38, 3000 + 4200 * iPower, p3 * 0.62, 260
  aEnv linseg 0, p3 * 0.30, 0.20 + 0.40 * iPower, p3 * 0.70, 0
  kPan linseg 0.5 - iDir * 0.42, p3, 0.5 + iDir * 0.42
  aNoise noise 1, 0
  aSwing butterbp aNoise * aEnv, kCentre, kCentre * 0.75
  aL, aR pan2 aSwing, kPan
  gaFxL += aL
  gaFxR += aR
endin

; The low accent that gives a critical detonation its weight. p4 is cast power.
instr 11
  kHz expseg 89, 0.20, 38, 0.15, 34
  aEnv linseg 0, 0.006, 0.37 * limit(p4, 0, 1), 0.044, 0.21, 0.30, 0
  aSub oscili aEnv, kHz
  gaFxL += aSub
  gaFxR += aSub
endin

instr 99
  aOutL, aOutR = SoftLimitPair(gaFxL, gaFxR, 0.94)
  ; The browser bypasses AudioSource.volume. Its trim belongs after the limiter.
  kGain = ampdb(chnget:k("fxGainDb"))
  out aOutL * kGain, aOutR * kGain
  clear gaFxL, gaFxR
endin

; Called only when replacing the active preset in a showcase panel.
instr 97
    turnoff3 10
    turnoff2i 10, 0, 0
    turnoff3 11
    turnoff2i 11, 0, 0
    turnoff3 99
    turnoff2i 99, 0, 0
    clear gaFxL, gaFxR
    schedule 99, 0, -1
    turnoff
endin
</CsInstruments>
<CsScore>
i 99 0 z
</CsScore>
</CsoundSynthesizer>
