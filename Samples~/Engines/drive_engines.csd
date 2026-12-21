<CsoundSynthesizer>
<CsOptions>
-o dac -d --messagelevel=2
</CsOptions>
; ==============================================
<CsInstruments>

sr	=	48000
ksmps	=	1
nchnls	=	2
0dbfs	=	1

gkSpeed chnexport "Speed", 1  ; input channel: Unity writes, Csound reads via chnget("Speed")
#include "m_scene_boat_engine.udo"
#include "m_scene_car_engine1.udo"
#include "m_scene_car_engine2.udo"
#include "m_scene_car_indicator.udo"
#include "m_scene_engine.udo"

; --- Interactive instruments (numbers 1-4, driven by Unity via gkSpeed) ---

instr Motor
	iMaxSpeed init 300
	iCaseFreq init 500
	kSpeed = gkSpeed
	aMotor = m_scene_engine(iMaxSpeed, iCaseFreq, kSpeed)
	outs(aMotor, aMotor)
endin

instr Boat
	iBrightness init 1
	iNumCylinders init 3
	kVolume init .7
	kSpeed = gkSpeed
	aBoat = m_scene_boat_engine(kSpeed, kVolume, iBrightness, iNumCylinders)
	outs(aBoat, aBoat)
endin

instr Car1
	iResonance init .4
	iBrightness init .2
	kSpeed = gkSpeed
	aCar = m_scene_car_engine1(kSpeed, iResonance, iBrightness)
	outs(aCar, aCar)
endin

instr Car2
	kSpeed = gkSpeed
	aCar = m_scene_car_engine2(kSpeed)
	outs(aCar, aCar)
endin

; --- Demo/auto instruments (self-contained speed curves, for score playback) ---

instr MotorAuto
	iMaxSpeed init 300
	iCaseFreq init 500
	kRandom = rspline:k(-.1, .1, .5, 3) + .8
	kSpeed = linseg:k(0, p3/4, 1, p3/4, 1, p3/4, 0, p3/4, 0)
	kSpeed *= kRandom
	aMotor = m_scene_engine(iMaxSpeed, iCaseFreq, kSpeed)
	outs(aMotor, aMotor)
endin

instr BoatAuto
	iBrightness init 1
	iNumCylinders init 3
	kVolume init .7
	kRandom = rspline:k(-.1, .1, .5, 3) + .8
	kSpeed = linseg:k(0, p3/4, 1, p3/4, 1, p3/4, 0, p3/4, 0)
	kSpeed *= kRandom
	aBoat = m_scene_boat_engine(kSpeed, kVolume, iBrightness, iNumCylinders)
	outs(aBoat, aBoat)
endin

instr Car1Auto
	iResonance init .4
	iBrightness init .2
	kRandom = rspline:k(-.1, .1, .5, 3) + .8
	kSpeed = linseg:k(0, p3/4, 1, p3/4, 1, p3/4, 0, p3/4, 0)
	kSpeed *= kRandom
	aCar = m_scene_car_engine1(kSpeed, iResonance, iBrightness)
	outs(aCar, aCar)
endin

instr Car2Auto
	kRandom = rspline:k(-.1, .1, .5, 3) + .8
	kSpeed = linseg:k(0, p3/4, 1, p3/4, 1, p3/4, 0, p3/4, 0)
	kSpeed *= kRandom
	aCar = m_scene_car_engine2(kSpeed)
	outs(aCar, aCar)
endin

instr IndicatorAuto
	kStyle = linseg(0, (p3/3 - .01), 0, .01, 1, (p3/3 - .01), 1, .01, 2, p3/3, 2)
	aOut = m_scene_car_indicator(kStyle)
	outs(aOut, aOut)
endin

instr Indicator
	kStyle = p4
	aOut = m_scene_car_indicator(kStyle)
	outs(aOut, aOut)
endin

</CsInstruments>
; ==============================================
<CsScore>
; Instruments are triggered at runtime by Unity (EngineAudioController.cs).
; f0 z keeps the score alive indefinitely without auto-starting any instrument.
f0 z
</CsScore>
</CsoundSynthesizer>