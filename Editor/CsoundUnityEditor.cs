/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

This interface would not have been possible without Richard Henninger's .NET interface to the Csound API.

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), 
to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF 
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR 
ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH 
THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

using Csound.Unity.Utilities.Components.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Csound.Unity.Utilities;
using Unity.Profiling;
using UnityEditor;
using UnityEditorInternal;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Csound.Unity
{
    // Deliberately NOT [CanEditMultipleObjects]. Every field here is drawn as
    // `m_x.value = EditorGUILayout.Field(m_x.value)`, with no change check. Under
    // multi-selection a SerializedProperty getter returns the FIRST target's value while
    // the setter writes to ALL of them, so a single repaint silently copied the first
    // instance's csoundString, csoundScore, settings and control channel values over every
    // other selected instance. Identical CSDs are the worse case, not the safer one: what
    // gets overwritten is the channel values, which is the only thing telling the instances
    // apart. Restoring the attribute means first wrapping every field in
    // BeginChangeCheck/EndChangeCheck and handling EditorGUI.showMixedValue.
    [CustomEditor(typeof(CsoundUnity))]
    [System.Serializable]
    public class CsoundUnityEditor : Editor
    {
        #region Fields

        CsoundUnity csoundUnity;
        private static readonly GUIContent UnityAudioMetersLabel = new GUIContent("Show Unity Audio Meters",
            "Show Unity's VU and DSP time meters in Play Mode. While enabled, the meters continuously repaint the Inspector, which can cause audio dropouts.");
        private static EditorToggle ShowUnityAudioMeters => AudioMonitorGUI.ShowUnityAudioMeters;
        private double _nextLiveRepaint;
        private static readonly ProfilerMarker RepaintMarker = new ProfilerMarker("CsoundUnity.Inspector.Repaint");
        private static readonly ProfilerMarker GuiEventMarker = new ProfilerMarker("CsoundUnity.Inspector.OtherEvents");

        public static CsoundUnityEditor window;

        SerializedProperty m_csoundFileName;
        SerializedProperty m_currentPreset;
        SerializedProperty m_currentPresetName;
        SerializedProperty m_csoundAsset;
        SerializedProperty m_csoundFileGUID;
        SerializedProperty m_csoundString;
        SerializedProperty m_csoundScore;
        SerializedProperty m_processAudio;
        SerializedProperty m_mute;
        SerializedProperty m_pauseProcessing;
        SerializedProperty m_initializeOnAwake;
        SerializedProperty m_logCsoundOutput;
        SerializedProperty m_loudVolumeWarning;
        SerializedProperty m_loudWarningThreshold;
        SerializedProperty m_updateOutputBuffer;
        SerializedProperty m_overrideSamplingRate;
        SerializedProperty m_audioRate;
        SerializedProperty m_controlRate;
        SerializedProperty m_ksmps;
        SerializedProperty m_enviromentSettings;
        SerializedProperty m_webGLSpatialization;
        SerializedProperty m_channelControllers;
        SerializedProperty m_availableAudioChannels;
        SerializedProperty m_drawTestScore;
        SerializedProperty m_drawSettings;
        SerializedProperty m_drawChannels;
        SerializedProperty m_drawAudioChannels;
        SerializedProperty m_drawCsoundString;
        SerializedProperty m_drawPresets;
        SerializedProperty m_showRuntimeEnvironmentPath;
        SerializedProperty m_currentPresetSaveFolder;
        SerializedProperty m_currentPresetLoadFolder;
        SerializedProperty m_drawPresetsLoad;
        SerializedProperty m_drawPresetsSave;
        SerializedProperty m_drawPresetsImport;
        SerializedProperty m_audioInputRoutes;
        SerializedProperty m_drawAudioInputRoutes;
        SerializedProperty m_muteAudioInputRoutes;
        ReorderableList audioInputRoutesList;
        SerializedProperty m_webGLAssetsList;
        SerializedProperty m_measureDspLoad;
        // Outside the Unity 6 guard: OnAudioFilterRead honours the fade too.
        SerializedProperty m_fadeInSeconds;
        // Not inside the Unity 6 guard below: audio routing exists on every version, the
        // component's _audioRoutingBufferSize field is unguarded, and the drawer at the bottom of
        // this file uses this property without a guard of its own.
        SerializedProperty m_audioRoutingBufferSize;
#if UNITY_6000_0_OR_NEWER
        SerializedProperty m_audioPath;
        SerializedProperty m_generatorStartupDelay;
#endif

        private Vector2 scrollPos;
        private Vector2 presetsScrollPos;
        bool drawEnvSettings;
        ReorderableList envList;
        private string _presetName;
        private string _presetWarning;
        private string[] _csoundUnityPresetAssetsGUIDs;
        private string[] _jsonPresetsPaths;
        private List<CsoundUnityPreset> _assignablePresets;
        private int _assignablePresetsSpace = 10;
        // Lazy flag: preset lists are populated the first time the Presets foldout
        // is opened (or on CSD change / Refresh click) to avoid scanning all project
        // JSON files on every OnEnable.
        private bool _presetsInitialized = false;
        private string _currentPresetImportFolder;
        private string _currentPresetImportFolderSave;
        private string _presetImportSubfolder = "Presets";
        private string _presetImportFile;
        private string _presetImportCsdPath;
        /// <summary>Channels whose pad is being dragged right now, keyed by the Y channel name.</summary>
        private readonly HashSet<string> _xypadDragging = new HashSet<string>();
        private static MethodInfo _powerSliderMethod;
        private readonly AudioMonitorGUI _audioMonitor = new AudioMonitorGUI();

        private const string CsdTemplatePath = "Packages/com.csound.csoundunity/Editor/Templates/CsoundTemplate.csd";

        // UI Layout section
        private bool _drawUILayout = false;
        private CsoundUnityUISettings _uiSettings;
        private SerializedObject _uiSettingsSerializedObject;
        private const string UISettingsSessionKey = "CsoundUnityEditor.UISettingsPath";
        private const string UISettingsDefaultPath = "Assets/CsoundUnityUISettings.asset";
        /// <summary>Name of the GameObject Create UI builds the widgets into.</summary>
        private const string GeneratedPanelName = "CabbageUI";

        private const string PrefabsFolder = "Packages/com.csound.csoundunity/Runtime/Utilities/Components/Prefabs";

        // Set by the background CsoundWorker scan; consumed on the main thread via EditorApplication.update.
        private volatile List<string> _pendingAudioChannels = null;
        // Full channel dictionary from the last scan — used for cross-checking against the Cabbage parser.
        private volatile IDictionary<string, CsoundUnityBridge.ChannelInfo> _pendingAllChannels = null;

        #endregion

        private static string LoadCsdTemplate()
        {
            var templatePath = Path.GetFullPath(CsdTemplatePath);
            if (File.Exists(templatePath))
                return File.ReadAllText(templatePath);
            Debug.LogWarning($"[CsoundUnity] CSD template not found at {CsdTemplatePath}. Using built-in fallback.");
            return "<CsoundSynthesizer>\n<CsOptions>\n-n -d\n</CsOptions>\n<CsInstruments>\nksmps = 32\nnchnls = 2\n0dbfs = 1\n\ninstr 1\nendin\n</CsInstruments>\n<CsScore>\nf0 z\n</CsScore>\n</CsoundSynthesizer>";
        }

        #region Unity messages

        void OnEnable()
        {
            csoundUnity = (CsoundUnity)target;
            // Poll for background-scan results every editor frame.
            // This is the ONLY safe way to react to background-thread work:
            // modifying EditorApplication.update from a non-main thread is not
            // thread-safe and causes the editor freeze the user reported.
            EditorApplication.update += CheckForPendingScan;

            m_csoundFileName = this.serializedObject.FindProperty("_csoundFileName");
            m_currentPreset = this.serializedObject.FindProperty("_currentPreset");
            m_currentPresetName = this.serializedObject.FindProperty("_currentPresetName");
            m_csoundAsset = this.serializedObject.FindProperty("_csoundAsset");
            m_csoundFileGUID = this.serializedObject.FindProperty("_csoundFileGUID");
            m_csoundString = this.serializedObject.FindProperty("_csoundString");
            m_csoundScore = this.serializedObject.FindProperty("csoundScore");
            m_processAudio = this.serializedObject.FindProperty("processClipAudio");
            m_mute = this.serializedObject.FindProperty("mute");
            m_pauseProcessing = this.serializedObject.FindProperty("pauseProcessing");
            m_initializeOnAwake = this.serializedObject.FindProperty("initializeOnAwake");
            m_logCsoundOutput = this.serializedObject.FindProperty("logCsoundOutput");
            m_loudVolumeWarning = this.serializedObject.FindProperty("loudVolumeWarning");
            m_loudWarningThreshold = this.serializedObject.FindProperty("loudWarningThreshold");
            m_updateOutputBuffer = this.serializedObject.FindProperty("updateOutputBuffer");
            m_overrideSamplingRate = this.serializedObject.FindProperty("overrideSamplingRate");
        	m_audioRate = this.serializedObject.FindProperty("audioRate");
        	m_controlRate = this.serializedObject.FindProperty("controlRate");
            m_ksmps = this.serializedObject.FindProperty("ksmps");
            m_enviromentSettings = this.serializedObject.FindProperty("environmentSettings");
            m_webGLSpatialization = this.serializedObject.FindProperty("_webGLSpatialization");
            m_channelControllers = this.serializedObject.FindProperty("_channels");
            m_availableAudioChannels = this.serializedObject.FindProperty("_availableAudioChannels");
            m_drawCsoundString = this.serializedObject.FindProperty("_drawCsoundString");
            m_drawTestScore = this.serializedObject.FindProperty("_drawTestScore");
            m_drawSettings = this.serializedObject.FindProperty("_drawSettings");
            m_drawChannels = this.serializedObject.FindProperty("_drawChannels");
            m_drawAudioChannels = this.serializedObject.FindProperty("_drawAudioChannels");
            m_drawPresets = this.serializedObject.FindProperty("_drawPresets");
            m_showRuntimeEnvironmentPath = this.serializedObject.FindProperty("_showRuntimeEnvironmentPath");
            m_currentPresetSaveFolder = this.serializedObject.FindProperty("_currentPresetSaveFolder");
            m_currentPresetLoadFolder = this.serializedObject.FindProperty("_currentPresetLoadFolder");
            m_drawPresetsLoad = this.serializedObject.FindProperty("_drawPresetsLoad");
            m_drawPresetsSave = this.serializedObject.FindProperty("_drawPresetsSave");
            m_drawPresetsImport = this.serializedObject.FindProperty("_drawPresetsImport");
            m_audioInputRoutes      = this.serializedObject.FindProperty("audioInputRoutes");
            m_drawAudioInputRoutes  = this.serializedObject.FindProperty("_drawAudioInputRoutes");
            m_muteAudioInputRoutes  = this.serializedObject.FindProperty("muteAudioInputRoutes");
            m_webGLAssetsList      = this.serializedObject.FindProperty("webGLAssetsList");
            m_measureDspLoad       = this.serializedObject.FindProperty("_measureDspLoad");

            // Restore UI settings reference across domain reloads / inspector rebuilds.
            if (_uiSettings == null)
            {
                var savedPath = SessionState.GetString(UISettingsSessionKey, "");
                if (!string.IsNullOrEmpty(savedPath))
                    _uiSettings = AssetDatabase.LoadAssetAtPath<CsoundUnityUISettings>(savedPath);
            }

            // displayHeader = false: the foldout in DrawAudioInputRoutes acts as the header.
            audioInputRoutesList = new ReorderableList(serializedObject, m_audioInputRoutes,
                draggable: true, displayHeader: false, displayAddButton: true, displayRemoveButton: true)
            {
                elementHeightCallback = index =>
                {
                    var elem = m_audioInputRoutes.GetArrayElementAtIndex(index);
                    return EditorGUI.GetPropertyHeight(elem, GUIContent.none, true) + 4f;
                },
                drawElementCallback = (rect, index, isActive, isFocused) =>
                {
                    rect.y      += 2f;
                    rect.height -= 4f;
                    var elem = m_audioInputRoutes.GetArrayElementAtIndex(index);
                    EditorGUI.PropertyField(rect, elem, GUIContent.none, true);
                }
            };
            m_fadeInSeconds = serializedObject.FindProperty("fadeInSeconds");
            m_audioRoutingBufferSize = serializedObject.FindProperty("_audioRoutingBufferSize");
#if UNITY_6000_0_OR_NEWER
            m_audioPath              = serializedObject.FindProperty("_audioPath");
            m_generatorStartupDelay  = serializedObject.FindProperty("_generatorStartupDelay");
#endif

            envList = new ReorderableList(serializedObject, m_enviromentSettings, true, true, true, true)
            {
                drawElementCallback = DrawEnvListItems,
                drawHeaderCallback = DrawEnvHeader,
                onAddCallback = EnvironmentSettingAddCallback,
                elementHeightCallback = EnvironmentSettingsHeightCallback
            };

            _jsonPresetsPaths = new string[] { };
            _csoundUnityPresetAssetsGUIDs = new string[] { };
            _assignablePresets = new List<CsoundUnityPreset>();
            _presetsInitialized = false;
            EditorApplication.projectChanged += OnProjectChanged;
            // React to file-watcher CSD reloads so the channel scan and preset
            // refresh also run when the CSD is saved from an external editor.
            CsoundFileWatcher.OnCsdChanged += OnWatcherCsdChanged;
        }

        void OnDisable()
        {
            CsoundFileWatcher.OnCsdChanged -= OnWatcherCsdChanged;
            _audioMonitor.Dispose();
            EditorApplication.projectChanged -= OnProjectChanged;
            EditorApplication.update -= CheckForPendingScan;
            EditorApplication.update -= WaitOneFrameToUpdatePresets;
            EditorApplication.update -= UpdatePresets;
            _uiSettingsSerializedObject = null;
            // Discard any in-flight scan results so ApplyPendingChannelScan
            // is not called on a destroyed editor instance.
            _pendingAudioChannels = null;
            _pendingAllChannels   = null;
        }

        #endregion

        private void OnProjectChanged() => _presetsInitialized = false;

        #region Inspector GUI

        public override void OnInspectorGUI()
        {
            using var sample = (Event.current.type == EventType.Repaint ? RepaintMarker : GuiEventMarker).Auto();
            // Unity's built-in AudioFilterGUI requests another repaint while drawing its meters.
            // Keep the full default inspector available without running that loop in normal playback.
            if (!Application.isPlaying || ShowUnityAudioMeters.Value)
            {
                try { base.DrawDefaultInspector(); }
                catch (NullReferenceException) { /* AudioFilterGUI can run without a current GUIView during layout. */ }
            }

            this.serializedObject.Update();

            DrawLoudClampNotice();

            EditorGUILayout.Space();
            DrawCaption();

            DropAreaGUI();
            DrawIncludedFiles();

            EditorGUILayout.Space();
            DrawSettings();

            EditorGUILayout.Space();
            DrawCsdString();

            EditorGUILayout.Space();
            DrawTestScore();

            EditorGUILayout.Space();
            DrawChannelControllers();

            EditorGUILayout.Space();
            DrawAudioInputRoutes();

            EditorGUILayout.Space();
            DrawAudioOutputPath();

            EditorGUILayout.Space();
            DrawAvailableChannelsList();

            EditorGUILayout.Space();
            DrawPresets();

            EditorGUILayout.Space();
            DrawAudioMonitor();

            EditorGUILayout.Space();
            EditorGUILayout.Space();
            DrawWebGLAssets();

            EditorGUILayout.Space();
            EditorGUILayout.Space();
            DrawUILayout();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawSettings()
        {
            m_drawSettings.boolValue = EditorGUILayout.Foldout(m_drawSettings.boolValue,
                new GUIContent("Settings",
                    "What Csound runs at, when it starts, what it does while it runs, what it " +
                    "sends outward, and what it reports."), true);
            if (m_drawSettings.boolValue)
            {
            EditorGUI.BeginDisabledGroup(Application.isPlaying);

            m_overrideSamplingRate.boolValue = EditorGUILayout.ToggleLeft(new GUIContent("Override sample rate (sr)",
                "Off: sr follows the audio device, so Csound's clock and Unity's agree.\n" +
                "On: you set sr yourself. If it differs from the device rate, Csound runs at a " +
                "different speed than Unity and scheduled notes arrive at the wrong real time."),
                m_overrideSamplingRate.boolValue);

            if (m_overrideSamplingRate.boolValue)
            {
                // sr — editable; clamp kr whenever sr shrinks below it
                EditorGUI.BeginChangeCheck();
                var newSr = EditorGUILayout.IntField(new GUIContent("Sample Rate (sr)",
                        "Csound's sample rate, in Hz. The sr declared in the csd is ignored."),
                        m_audioRate.intValue);
                if (EditorGUI.EndChangeCheck())
                {
                    m_audioRate.intValue = Mathf.Max(1, newSr);
                    SnapKrToSr(m_audioRate.intValue, m_controlRate, m_ksmps);
                }
            }
            else
            {
                // sr — locked to device rate; snap kr whenever device sr differs from serialized value
                m_audioRate.intValue = AudioSettings.outputSampleRate;
                SnapKrToSr(m_audioRate.intValue, m_controlRate, m_ksmps);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent("Sample Rate (sr)",
                    "Read from the audio device, so Csound and Unity always agree. " +
                    "The sr declared in the csd is ignored."),
                    new GUIContent($"{AudioSettings.outputSampleRate} Hz", "AudioSettings.outputSampleRate"));
                // The audio system only picks up a changed rate when it restarts, and an inspector
                // that is not being looked at does not repaint. This reads it again and hands it to
                // Csound; it asks the audio settings for nothing, and changes none of them.
                if (GUILayout.Button(new GUIContent("↺",
                        "Read the rate Unity is running at again, and give it to Csound."),
                        GUILayout.Width(24)))
                {
                    m_audioRate.intValue = AudioSettings.outputSampleRate;
                    SnapKrToSr(m_audioRate.intValue, m_controlRate, m_ksmps);
                }
                EditorGUILayout.EndHorizontal();
            }

            // kr — always editable (independent of the sr toggle)
            {
                EditorGUI.BeginChangeCheck();
                var newKr = EditorGUILayout.IntField(new GUIContent("Control Rate (kr)",
                    "Control periods per second: how often Csound updates k-rate values, meaning " +
                    "envelopes, LFOs, and the channels written from Unity. Editing it sets ksmps " +
                    "to sr / kr."),
                    m_controlRate.intValue);
                if (EditorGUI.EndChangeCheck())
                {
                    int clampedKr = Mathf.Clamp(newKr, 1, m_audioRate.intValue);
                    m_controlRate.intValue = clampedKr;
                    // Keep ksmps in sync when user edits kr directly.
                    if (m_ksmps != null && clampedKr > 0)
                        m_ksmps.intValue = Mathf.Max(1, m_audioRate.intValue / clampedKr);
                }
            }

            // ksmps — editable shortcut: editing it updates kr = sr / ksmps and stores ksmps
            {
                var sr    = m_audioRate.intValue;
                var kr    = Mathf.Max(1, m_controlRate.intValue);
                var ksmps = m_ksmps != null && m_ksmps.intValue > 0
                    ? m_ksmps.intValue
                    : Mathf.Max(1, Mathf.RoundToInt(sr / (float)kr));

                EditorGUI.BeginChangeCheck();
                var newKsmps = EditorGUILayout.IntField(new GUIContent("ksmps  (= sr / kr)",
                    "Samples Csound computes per control period. Higher means fewer calls per " +
                    "audio block and less CPU, with coarser modulation. The value in the csd is " +
                    "the default shown here. On the IAudioGenerator path, Unity's block size must " +
                    "be an exact multiple of it."),
                    ksmps);
                if (EditorGUI.EndChangeCheck())
                {
                    newKsmps = Mathf.Max(1, newKsmps);
                    m_controlRate.intValue = Mathf.Max(1, sr / newKsmps);
                    if (m_ksmps != null) m_ksmps.intValue = newKsmps;
                }
            }

            EditorGUI.EndDisabledGroup();

            EditorGUILayout.HelpBox(
                "ksmps = sr / kr.  Higher ksmps → lower CPU usage, lower control-rate precision.\n" +
                "Typical values: 10–64.  ksmps = 1 is accurate but CPU-intensive.",
                MessageType.None);

            // Warning when ksmps == 1
            {
                var sr    = m_audioRate.intValue;
                var kr    = Mathf.Max(1, m_controlRate.intValue);
                var ksmps = Mathf.Max(1, Mathf.RoundToInt(sr / (float)kr));
                if (ksmps <= 1)
                {
                    int suggestedKr = Mathf.Max(1, sr / 20);
                    EditorGUILayout.HelpBox(
                        $"ksmps = 1: Csound updates every sample — very high CPU usage.\n" +
                        $"To reduce load, increase ksmps (e.g. set kr = {suggestedKr} for ksmps ≈ 20).",
                        MessageType.Warning);
                }
            }
                // Lifecycle.
                m_initializeOnAwake.boolValue = EditorGUILayout.Toggle(new GUIContent("Initialize On Awake", "If disabled, call Initialize() manually from an external script."), m_initializeOnAwake.boolValue);

                EditorGUILayout.Space();

                // What it does while it runs.
                EditorGUI.BeginChangeCheck();
                m_processAudio.boolValue = EditorGUILayout.Toggle(new GUIContent("Process Audio Clip",
                    "On: the AudioSource's clip is fed into Csound's input, for an orchestra that " +
                    "reads it with inch, and Csound's output replaces the clip.\n" +
                    "Off: Csound's output is multiplied by what the AudioSource carries, which is " +
                    "how Unity's 3D panning and mixer effects reach it.\n" +
                    "Clip audio keeps arriving while muted, and stops while paused."),
                    m_processAudio.boolValue);
                if (EditorGUI.EndChangeCheck())
                {
                    csoundUnity.ClearSpin();
                }
                m_mute.boolValue = EditorGUILayout.Toggle(new GUIContent("Mute Csound",
                    "Silence the output. Csound keeps performing, so the score stays in time and " +
                    "routed destinations receive silence."), m_mute.boolValue);
                if (m_pauseProcessing != null)
                    m_pauseProcessing.boolValue = EditorGUILayout.Toggle(new GUIContent("Pause Processing",
                        "Silence the output AND stop Csound performing — no DSP work at all. The score " +
                        "freezes, so unpausing resumes exactly where it stopped. Nothing is torn down, " +
                        "unlike disabling the GameObject or calling Stop()."), m_pauseProcessing.boolValue);

                EditorGUILayout.Space();

                // What it sends outward: the finished block to whoever reads it, and the position
                // to the csd. Neither changes what the instance plays; both cost something per block
                // or per frame, and both are turned on because something else is listening.
                m_updateOutputBuffer.boolValue = EditorGUILayout.Toggle(new GUIContent("Update Output Buffer",
                    "Publish every finished DSP block to OutputBuffer, where the main thread can " +
                    "read it. The Audio Monitor needs this. It costs one copy per block, so leave " +
                    "it off unless something is reading."),
                    m_updateOutputBuffer.boolValue);
                EditorGUILayout.PropertyField(m_webGLSpatialization,
                    new GUIContent("WebGL Spatialization",
                        "Send this instance's position to the csd on WebGL, as the channels " +
                        "azimuth, elevation and rolloff, once a frame."));

                EditorGUILayout.Space();

                // Lenses, not behaviour: nothing below changes what comes out.
                m_logCsoundOutput.boolValue = EditorGUILayout.Toggle(new GUIContent("Log Csound Output",
                    "Send Csound's own messages to the Unity console. The place to look when a csd " +
                    "does not sound. A talkative orchestra can slow the editor down."),
                    m_logCsoundOutput.boolValue);
                m_loudVolumeWarning.boolValue = EditorGUILayout.Toggle(new GUIContent("Loud Volume Warning",
                    "Warn in the console when a sample is louder than the threshold below, and clamp " +
                    "it to that threshold, on every audio path. The threshold is the ceiling, so " +
                    "nothing louder leaves the component."),
                    m_loudVolumeWarning.boolValue);
                if (m_loudVolumeWarning.boolValue)
                    m_loudWarningThreshold.floatValue = EditorGUILayout.FloatField(new GUIContent("Warning Threshold",
                        "The ceiling, and the value that triggers the warning. 1 is full scale, so " +
                        "the default of 10 only catches real runaways; set it to 1 to let nothing " +
                        "past full scale."),
                        m_loudWarningThreshold.floatValue, GUILayout.MaxWidth(Screen.width / 2 + 20));

                ScanOnExternalSave.Value = EditorGUILayout.Toggle(new GUIContent("Scan On External Save",
                    "Ask Csound for a csd's channels when it is saved in another editor. Asking means " +
                    "compiling and running the csd, so with this off the serialized Audio Channels " +
                    "list keeps to what the csd's own text declares: assigning a csd and the refresh " +
                    "button always ask. An editor preference: it holds for every CsoundUnity, and for every project " +
                    "you open with this Unity."),
                    ScanOnExternalSave.Value);

                EditorGUILayout.Space();
                ShowUnityAudioMeters.Value = EditorGUILayout.ToggleLeft(UnityAudioMetersLabel, ShowUnityAudioMeters.Value);
                DrawDspLoad();

                EditorGUILayout.Space();
                EditorGUI.indentLevel++;
                drawEnvSettings = EditorGUILayout.Foldout(drawEnvSettings,
                    new GUIContent("Csound Global Environment Folders",
                        "Where Csound looks for sound files, plugins and soundfonts, per platform. " +
                        "These are the SFDIR, SSDIR, SADIR, INCDIR and OPCODE7DIR64 variables."));
                if (drawEnvSettings)
                {
                    EditorGUI.indentLevel++;
                    envList.DoLayoutList();
                    EditorGUI.indentLevel--;
                }

                EditorGUI.indentLevel--;
            }
        }

        private void DrawAudioOutputPath()
        {
#if UNITY_6000_0_OR_NEWER
            if (m_audioPath == null) return;

            EditorGUILayout.LabelField(new GUIContent("Audio Output Path",
                "How the audio leaves Csound and reaches the hardware. Cannot be changed while " +
                "the scene is playing."), EditorStyles.boldLabel);

            EditorGUI.BeginDisabledGroup(Application.isPlaying);
            EditorGUILayout.PropertyField(m_audioPath, new GUIContent("Audio Path",
                "OnAudioFilterRead: classic path, works on all Unity versions. Audio flows through AudioSource → AudioMixer.\n\n" +
                "IAudioGenerator: Unity 6+ path. Drives the AudioSource directly — integrates with the AudioMixer graph. Requires an AudioSource component.\n\n" +
                "RootOutput: Unity 6+ path. Bypasses the AudioMixer entirely. Audio is mixed additively into the main hardware output. The AudioSource is not used, and 3D spatialization and mixer effects are not applied."));

            // Outside the per-path branches: all three paths honour it.
            EditorGUILayout.PropertyField(m_fadeInSeconds, new GUIContent("Fade In (s)",
                "Seconds to ramp the output up from silence when Csound starts, masking the\n" +
                "transient of chained sources that have not filled their buffers yet.\n" +
                "0 (the default) starts at full level."));

            var path = (Csound.Unity.AudioPath)m_audioPath.enumValueIndex;

            if (path == Csound.Unity.AudioPath.IAudioGenerator)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.Slider(m_generatorStartupDelay, 0f, 2f,
                    new GUIContent("Startup Delay (s)",
                        "Seconds to wait after Csound initialises before AudioSource.Play() is called.\n" +
                        "Useful when this instance receives audio via Audio Input Routes: a small delay\n" +
                        "(e.g. 0.1 s) lets all chained sources finish initialising before playback starts."));
                EditorGUI.indentLevel--;
            }
            else if (path == Csound.Unity.AudioPath.RootOutput)
            {
                EditorGUILayout.HelpBox(
                    "RootOutput bypasses the AudioMixer. Audio is written directly to hardware output.\n" +
                    "3D spatialization and mixer effects are not applied.\n" +
                    "The AudioSource is not used on this path: its volume, mute and 3D settings do nothing.",
                    MessageType.Info);
            }
            EditorGUI.EndDisabledGroup();
#else
            EditorGUILayout.LabelField(new GUIContent("Audio Output Path",
                "How the audio leaves Csound and reaches the hardware. Cannot be changed while " +
                "the scene is playing."), EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("IAudioGenerator and RootOutput require Unity 6+. Using OnAudioFilterRead.", MessageType.None);

            EditorGUILayout.PropertyField(m_fadeInSeconds, new GUIContent("Fade In (s)",
                "Seconds to ramp the output up from silence when Csound starts, masking the\n" +
                "transient of chained sources that have not filled their buffers yet.\n" +
                "0 (the default) starts at full level."));
#endif
        }

        private void DrawAudioInputRoutes()
        {
            if (audioInputRoutesList == null || m_drawAudioInputRoutes == null) return;

            EditorGUILayout.BeginHorizontal();
            m_drawAudioInputRoutes.boolValue = EditorGUILayout.Foldout(
                m_drawAudioInputRoutes.boolValue,
                new GUIContent("Audio Input Routes",
                    "Audio coming in from other CsoundUnity instances, which arrives in this one's " +
                    "input buffer where the orchestra reads it with inch."), true);
            if (m_muteAudioInputRoutes != null)
            {
                var muteLabel = new GUIContent("Mute", "Silence all routes without removing them");
                var wasMuted = m_muteAudioInputRoutes.boolValue;
                var nowMuted = GUILayout.Toggle(wasMuted, muteLabel, GUI.skin.button, GUILayout.Width(48));
                if (nowMuted != wasMuted) m_muteAudioInputRoutes.boolValue = nowMuted;
            }
            if (GUILayout.Button(new GUIContent("⬡", "Open Audio Route Graph window"), GUILayout.Width(24), GUILayout.Height(18)))
                AudioRouteGraphWindow.Open();
            EditorGUILayout.EndHorizontal();

            if (!m_drawAudioInputRoutes.boolValue) return;
            if (m_audioRoutingBufferSize != null)
            {
                var routingSizes  = new[] { 64, 128, 256, 512, 1024, 2048, 4096, 8192 };
                var routingLabels = new[] { "64", "128", "256", "512 (default)", "1024", "2048", "4096", "8192" };
                var currentSize = m_audioRoutingBufferSize.intValue;
                var currentIdx  = System.Array.IndexOf(routingSizes, currentSize);
                if (currentIdx < 0) currentIdx = 3; // default to 512
                EditorGUI.BeginChangeCheck();
                var newIdx = EditorGUILayout.Popup(
                    new GUIContent("Routing Buffer Size",
                        "Number of frames pre-mixed per routing batch.\n\n" +
                        "Larger values reduce CPU overhead at the cost of slightly higher latency " +
                        "for routing changes. At ksmps=1 a size of 512 reduces route evaluations " +
                        "from 44100/sec to ~86/sec. Must be >= ksmps (clamped automatically)."),
                    currentIdx, routingLabels);
                if (EditorGUI.EndChangeCheck())
                    m_audioRoutingBufferSize.intValue = routingSizes[newIdx];
            }
            audioInputRoutesList.DoLayoutList();
        }

        private void DrawWebGLAssets()
        {
            if (m_webGLAssetsList == null) return;
            EditorGUILayout.PropertyField(m_webGLAssetsList,
                new GUIContent("WebGL Assets List",
                    "Assets that must be present in StreamingAssets for WebGL builds.\n" +
                    "Populated automatically by ScanWebGLAssets() when a WebGL environment setting is configured."),
                true);
        }

        private void DrawCaption()
        {
            var infoText = "";
            if (m_channelControllers != null)
            {
                infoText = "No title";
                var channels = csoundUnity != null ? csoundUnity.channels : null;
                for (int i = 0; channels != null && i < channels.Count; i++)
                {
                    var controller = channels[i];
                    if (controller?.type == null || !controller.type.Contains("form")) continue;
                    infoText = controller.caption;
                    break;
                }
            }

            EditorGUILayout.HelpBox(infoText, MessageType.None);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Csound file", m_csoundFileName.stringValue);
        }

        private void DrawCsdString()
        {

            m_drawCsoundString.boolValue = EditorGUILayout.Foldout(m_drawCsoundString.boolValue,
                new GUIContent("Edit Csd Section",
                    "The text of the csd, editable here. Press Play to hear a change, and the " +
                    "button at the bottom to write it back to the file on disk."), true);
            if (m_drawCsoundString.boolValue && m_csoundString.stringValue.Length > 30)
            {
                var lines = m_csoundString.stringValue.Split('\n').Length;
                scrollPos = EditorGUILayout.BeginScrollView(scrollPos, GUILayout.Height(Mathf.Min(Mathf.Max(30, lines * 30), 500f)));

                m_csoundString.stringValue = EditorGUILayout.TextArea(m_csoundString.stringValue);

                EditorGUILayout.EndScrollView();

                EditorGUILayout.HelpBox("You can modify the csd file content, and you can test the changes pressing play. \nTo save the changes on the csd file, press the button below", MessageType.None);

                if (GUILayout.Button("Save CSD on disk"))
                {
                    var assetPath = AssetDatabase.GUIDToAssetPath(m_csoundFileGUID.stringValue);
                    if (string.IsNullOrEmpty(assetPath))
                    {
                        Debug.LogError("[CsoundUnity] Cannot save: this component has no csd asset " +
                                       "assigned, so there is no file to write to. Assign one, or use " +
                                       "the CREATE button to make a new csd.");
                    }
                    else
                    {
                        // GetFullPath, the same resolution SetCsd uses to read it back: an asset
                        // path inside a package is virtual and cannot be written to directly.
                        var fullPath = Path.GetFullPath(assetPath);
                        try
                        {
                            File.WriteAllText(fullPath, m_csoundString.stringValue);
                            AssetDatabase.ImportAsset(assetPath);
                            if (csoundUnity != null)
                            {
                                csoundUnity.ResolveIncludesForFile(fullPath, m_csoundString.stringValue);
                                EditorUtility.SetDirty(csoundUnity);
                                serializedObject.Update();
                            }
                            Debug.Log($"[CsoundUnity] csd saved: {assetPath}");
                        }
                        catch (System.Exception e)
                        {
                            Debug.LogError($"[CsoundUnity] Could not save the csd to {fullPath}: {e.Message}");
                        }
                    }
                }
            }
        }

        private bool _drawIncludedFiles;

        private void DrawIncludedFiles()
        {
            if (csoundUnity == null) return;
            var includes = csoundUnity.IncludedFiles;
            if (includes == null || includes.Count == 0) return;

            EditorGUILayout.Space(4);
            _drawIncludedFiles = EditorGUILayout.Foldout(_drawIncludedFiles,
                new GUIContent($"Includes ({includes.Count})",
                    "Files resolved from #include directives inside <CsInstruments> (.udo, .orc, .inc) " +
                    "and serialized with this component so builds on all platforms (including Android " +
                    "and WebGL) need no include files on disk."), true);

            if (!_drawIncludedFiles) return;

            var csdAssetPath = AssetDatabase.GUIDToAssetPath(m_csoundFileGUID.stringValue);
            var csdFullDir = !string.IsNullOrEmpty(csdAssetPath)
                ? Path.GetDirectoryName(Path.GetFullPath(csdAssetPath))
                : null;

            EditorGUI.indentLevel++;
            for (var i = 0; i < includes.Count; i++)
            {
                var inc = includes[i];
                var fullPath = csoundUnity.ResolveIncludeFullPath(inc.projectRelativePath, csdFullDir);
                var displayPath = GetRelativeDisplayPath(csdFullDir, fullPath, inc.includePath);
                var tooltip = !string.IsNullOrEmpty(fullPath) ? fullPath : inc.includePath;

                var assetPath = ResolveUnityAssetPath(inc.projectRelativePath, fullPath);
                var assetObj = !string.IsNullOrEmpty(assetPath)
                    ? AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath)
                    : null;

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent(displayPath, tooltip), EditorStyles.miniLabel);
                using (new EditorGUI.DisabledScope(assetObj == null))
                {
                    if (GUILayout.Button(new GUIContent("Select", "Select this included file in the Project window."),
                        EditorStyles.miniButton, GUILayout.Width(54)))
                    {
                        EditorGUIUtility.PingObject(assetObj);
                        Selection.activeObject = assetObj;
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(2);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refresh", EditorStyles.miniButton, GUILayout.Width(72)))
            {
                csoundUnity.SetCsd(csoundUnity.csoundFileGUID);
                EditorUtility.SetDirty(csoundUnity);
                serializedObject.Update();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUI.indentLevel--;
        }

        private static string GetRelativeDisplayPath(string csdFullDir, string incFullPath, string fallback)
        {
            if (string.IsNullOrEmpty(csdFullDir) || string.IsNullOrEmpty(incFullPath))
                return fallback;
            try
            {
                var baseDir = csdFullDir.TrimEnd('/', '\\') + Path.DirectorySeparatorChar;
                var baseUri = new Uri(baseDir);
                var targetUri = new Uri(incFullPath);
                return Uri.UnescapeDataString(baseUri.MakeRelativeUri(targetUri).ToString()).Replace('\\', '/');
            }
            catch
            {
                return fallback;
            }
        }

        private static string ResolveUnityAssetPath(string projectRelativePath, string fullPath)
        {
            if (!string.IsNullOrEmpty(projectRelativePath))
            {
                var norm = projectRelativePath.Replace('\\', '/');
                if (norm.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                    norm.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
                    return norm;
            }
            if (!string.IsNullOrEmpty(fullPath))
            {
                var dataPath = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
                if (fullPath.StartsWith(dataPath + "/", StringComparison.OrdinalIgnoreCase))
                    return "Assets/" + fullPath.Substring(dataPath.Length + 1);
            }
            return null;
        }

        private void DrawTestScore()
        {
            m_drawTestScore.boolValue = EditorGUILayout.Foldout(m_drawTestScore.boolValue,
                new GUIContent("Test Score Section",
                    "Send one score event by hand while the scene plays, to try an instrument " +
                    "without wiring anything to it."), true);
            if (m_drawTestScore.boolValue)
            {
                EditorGUILayout.HelpBox("Write test score here, syntax: \n\n\tp1\tp2\tp3\tp4\t...\tpN\ni\tinum\tstart\tdur\t...\t...\t...", MessageType.None);
                m_csoundScore.stringValue = EditorGUILayout.TextField(m_csoundScore.stringValue);

                if (GUILayout.Button("Send score") && m_csoundScore.stringValue.Length > 3 && Application.isPlaying && csoundUnity != null)
                {
                    Debug.Log("sending score: " + m_csoundScore.stringValue);
                    csoundUnity.SendScoreEvent(m_csoundScore.stringValue);
                }
            }
        }

        private void DrawAvailableChannelsList()
        {
            m_drawAudioChannels.boolValue = EditorGUILayout.Foldout(m_drawAudioChannels.boolValue,
                new GUIContent("Audio Channels",
                    "The named audio channels this csd publishes with chnset. Audio input routes " +
                    "and CsoundUnityChild read from this list."), true);
            if (m_drawAudioChannels.boolValue)
            {
                if (m_availableAudioChannels != null)
                {
                    if (m_availableAudioChannels.arraySize < 1)
                    {
                        EditorGUILayout.HelpBox("No Audio Channels available", MessageType.None);
                        return;
                    }

                    EditorGUILayout.HelpBox("Available Audio Channels", MessageType.None);
                    for (int i = 0; i < m_availableAudioChannels.arraySize; i++)
                    {
                        var ac = m_availableAudioChannels.GetArrayElementAtIndex(i);
                        EditorGUILayout.LabelField($"Channel {i}", ac.stringValue);

                        // TODO DRAW A VU METER FOR EVERY CHANNEL?
                    }

                }
            }
        }

        /// Returns the folder currently shown/active in the Project window.
        /// Uses ProjectWindowUtil.GetActiveFolderPath (internal Unity API via reflection).
        /// Falls back to the selected asset's folder, then to "Assets".
        private static string GetActiveFolderPath()
        {
            try
            {
                var method = typeof(ProjectWindowUtil).GetMethod(
                    "GetActiveFolderPath",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (method != null)
                {
                    var result = method.Invoke(null, null) as string;
                    if (!string.IsNullOrEmpty(result)) return result;
                }
            }
            catch { }

            // Fallback: use selected object's folder
            var selected = Selection.activeObject;
            if (selected != null)
            {
                var path = AssetDatabase.GetAssetPath(selected);
                if (!string.IsNullOrEmpty(path))
                    return System.IO.Directory.Exists(path)
                        ? path
                        : System.IO.Path.GetDirectoryName(path);
            }

            return "Assets";
        }

        /// <summary>
        /// The order the project's csd take in the menu: those lying loose in Assets first, the
        /// folders after them, each group by name.
        /// </summary>
        private static int InProjectOrder(string a, string b)
        {
            var place = InFolder(a).CompareTo(InFolder(b));
            return place != 0 ? place : string.Compare(a, b, System.StringComparison.OrdinalIgnoreCase);
        }

        private static int InFolder(string path) => path.IndexOf('/', "Assets/".Length) < 0 ? 0 : 1;

        /// <summary>
        /// The csd files of the project, as a menu dropping from the object field's picker button.
        /// </summary>
        /// <param name="under">The button the menu drops from.</param>
        /// <param name="assigned">The csd assigned now, which the menu ticks.</param>
        private void ShowCsdMenu(Rect under, DefaultAsset assigned)
        {
            var current = assigned == null ? null : AssetDatabase.GetAssetPath(assigned);
            new CsdDropdown(current, guid =>
            {
                if (this == null || csoundUnity == null) return;
                Undo.RecordObject(target, "Set Csd");
                SetCsd(guid);
                EditorUtility.SetDirty(csoundUnity.gameObject);
            }).Show(under);
        }

        private sealed class CsdDropdown : AdvancedDropdown
        {
            private sealed class Entry : AdvancedDropdownItem
            {
                internal readonly string Guid;

                // AdvancedDropdown renders per-item tooltips but exposes their setter only internally.
                private static readonly PropertyInfo Tooltip = typeof(AdvancedDropdownItem).GetProperty(
                    "tooltip", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                internal Entry(string name, string guid, bool selected, string path = null) : base(selected ? name + "  ✓" : name)
                {
                    Guid = guid;
                    if (path != null && Tooltip != null && Tooltip.CanWrite) Tooltip.SetValue(this, path);
                }
            }

            private readonly string _current;
            private readonly Action<string> _choose;

            internal CsdDropdown(string current, Action<string> choose) : base(new AdvancedDropdownState())
            {
                _current = current;
                _choose = choose;
                minimumSize = new Vector2(420f, 340f);
            }

            protected override AdvancedDropdownItem BuildRoot()
            {
                var root = new AdvancedDropdownItem("CSD");
                root.AddChild(new Entry("None", null, string.IsNullOrEmpty(_current)));
                root.AddSeparator();

                var project = new List<string>();
                var packages = new List<string>();
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var duplicates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var guid in AssetDatabase.FindAssets("t:DefaultAsset"))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".csd", StringComparison.OrdinalIgnoreCase)) continue;
                    (path.StartsWith("Assets/", StringComparison.Ordinal) ? project : packages).Add(path);
                    var name = Path.GetFileName(path);
                    if (!names.Add(name)) duplicates.Add(name);
                }

                project.Sort(InProjectOrder);
                packages.Sort(StringComparer.OrdinalIgnoreCase);
                var folders = new Dictionary<string, AdvancedDropdownItem>();
                foreach (var path in project)
                    AddFile(path, path.Substring("Assets/".Length));
                if (project.Count > 0 && packages.Count > 0) root.AddSeparator();
                foreach (var path in packages)
                    AddFile(path, path);
                return root;

                void AddFile(string path, string relative)
                {
                    var parent = root;
                    var folderPath = string.Empty;
                    var parts = relative.Split('/');
                    for (int i = 0; i < parts.Length - 1; i++)
                    {
                        folderPath += "/" + parts[i];
                        if (!folders.TryGetValue(folderPath, out var folder))
                        {
                            folder = new AdvancedDropdownItem(parts[i]);
                            parent.AddChild(folder);
                            folders.Add(folderPath, folder);
                        }
                        parent = folder;
                    }

                    var name = Path.GetFileName(path);
                    if (duplicates.Contains(name))
                        name += "  -  " + path.Substring(0, path.LastIndexOf('/'));
                    parent.AddChild(new Entry(name, AssetDatabase.AssetPathToGUID(path), path == _current, path));
                }
            }

            protected override void ItemSelected(AdvancedDropdownItem item)
            {
                if (item is Entry entry) _choose(entry.Guid);
            }
        }

        public void DropAreaGUI()
        {
            // Ensure the reference stays null (not a stale non-DefaultAsset) if assignment fails.
            if (m_csoundAsset.objectReferenceValue as DefaultAsset == null)
                m_csoundAsset.objectReferenceValue = null;

            var obj = (DefaultAsset)m_csoundAsset.objectReferenceValue;
            EditorGUILayout.BeginHorizontal();

            // The change check covers the object field alone. Wrapping the refresh button in it
            // too made a click on that button register as a change, so the branch below fired as
            // well and the CSD was set — and rescanned — twice per click.
            var row = EditorGUILayout.GetControlRect(GUILayout.ExpandWidth(true));
            var circle = new Rect(row.xMax - 19f, row.y, 19f, row.height);

            // The picker button is the last 19 px of the field's rect. The click is taken before
            // the field sees it, and opens the menu of csd; a Unity that draws the button wider
            // leaves the click to the field and its own picker.
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
                GUI.enabled && circle.Contains(Event.current.mousePosition))
            {
                ShowCsdMenu(circle, obj);
                Event.current.Use();
            }

            EditorGUI.BeginChangeCheck();
            obj = (DefaultAsset)EditorGUI.ObjectField(row, new GUIContent("Csd Asset",
                "The .csd this instance compiles. Dropping one here reads its Cabbage block and " +
                "fills the Control Channels list below."),
                obj, typeof(DefaultAsset), false);
            var assetFieldChanged = EditorGUI.EndChangeCheck();

            EditorGUI.BeginDisabledGroup(obj == null || EditorApplication.isPlayingOrWillChangePlaymode);
            if (GUILayout.Button(new GUIContent("↺",
                    "Reload the CSD from disk and restore its control defaults in Edit Mode."),
                    GUILayout.Width(24)) && obj != null)
            {
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string refreshGuid, out long _))
                {
                    Undo.RecordObject(target, "Refresh Csd");
                    SetCsd(refreshGuid, refresh: true);
                }
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            if (assetFieldChanged)
            {
                Undo.RecordObject(target, "Set Csd");
                if (obj == null ||
                    !AssetDatabase.GetAssetPath(obj).EndsWith(".csd", true, System.Globalization.CultureInfo.CurrentCulture))
                {
                    SetCsd(null);
                }
                else
                {
                    if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long _))
                        SetCsd(guid);
                    else
                    {
                        Debug.LogWarning("GUID NOT FOUND");
                        SetCsd(null);
                    }
                }
                EditorUtility.SetDirty(csoundUnity.gameObject);
            }

            // CREATE button — shown only when no CSD is assigned
            if (m_csoundAsset.objectReferenceValue == null)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("CREATE", GUILayout.Width(80)))
                {
                    // Use the folder currently active in the Project window, fallback to Assets/
                    string folder = GetActiveFolderPath();

                    string baseName = "CsoundTemplate";
                    string filePath = $"{folder}/{baseName}.csd";
                    int suffix = 1;
                    while (System.IO.File.Exists(filePath))
                        filePath = $"{folder}/{baseName}_{suffix++}.csd";

                    System.IO.File.WriteAllText(filePath, LoadCsdTemplate());
                    AssetDatabase.Refresh();

                    var newAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(filePath);
                    if (newAsset != null &&
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(newAsset, out string newGuid, out long _))
                    {
                        Undo.RecordObject(target, "Create Csd");
                        SetCsd(newGuid);
                    }
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        /// <summary>
        /// Names the channels whose value sits outside the range the csd declares.
        /// <para>
        /// It gets there from a preset saved when the range was wider: the value is applied as it
        /// was saved, on purpose. The warning matters because the fields below <b>clamp on edit</b>:
        /// touching one of them replaces the stored value with the edge of the range, and there is
        /// no getting it back.
        /// </para>
        /// </summary>
        private void DrawOutOfRangeWarning()
        {
            if (m_channelControllers == null) return;

            // The value comes from the serialized array, which is the copy being edited; the range
            // and the kind of widget come from the channel, which is what decides.
            var definitions = csoundUnity == null ? null : csoundUnity.channels;
            if (definitions == null) return;

            List<string> outside = null;
            for (int i = 0; i < m_channelControllers.arraySize && i < definitions.Count; i++)
            {
                var definition = definitions[i];
                if (definition == null) continue;

                var value = m_channelControllers.GetArrayElementAtIndex(i)
                                                .FindPropertyRelative("value").floatValue;
                if (!definition.IsOutOfRange(value)) continue;

                (outside ?? (outside = new List<string>()))
                    .Add($"{definition.channel} = {definition.ToCsoundValue(value)} " +
                         $"({definition.min}–{definition.max})");
            }

            if (outside == null) return;

            const int shown = 6;
            var listed = outside.Count <= shown
                ? string.Join(", ", outside)
                : string.Join(", ", outside.GetRange(0, shown)) + $", and {outside.Count - shown} more";

            EditorGUILayout.HelpBox(
                $"Outside the range this csd declares: {listed}.\n" +
                $"The value is kept as it is, most likely from a preset saved against wider ranges. " +
                $"Editing the field will clamp it to the range, and the stored value is then lost.",
                MessageType.Warning);
        }

        /// <summary>
        /// Right-click on the Control Channels foldout to copy or paste the channel values through
        /// the system clipboard.
        /// <para>
        /// A [ContextMenu] on the component would have been free, but it lives on the component
        /// header — nowhere near the channels it acts on. This is where you are already looking
        /// when you want to keep a set of values before trying something else.
        /// </para>
        /// </summary>
        private void DrawChannelsContextMenu(Rect foldoutRect)
        {
            var e = Event.current;
            if (e.type != EventType.ContextClick || !foldoutRect.Contains(e.mousePosition)) return;
            if (csoundUnity == null) return;

            var menu = new GenericMenu();

            AddMenuItem(menu, "Copy Channels",
                csoundUnity.channels != null && csoundUnity.channels.Count > 0,
                () => csoundUnity.CopyChannelsToClipboard());

            AddMenuItem(menu, "Paste Channels",
                !string.IsNullOrWhiteSpace(GUIUtility.systemCopyBuffer),
                () => { if (csoundUnity.PasteChannelsFromClipboard()) EditorUtility.SetDirty(csoundUnity); });

            menu.ShowAsContext();
            e.Use();
        }

        private static void AddMenuItem(GenericMenu menu, string label, bool enabled, GenericMenu.MenuFunction fn)
        {
            var content = new GUIContent(label);
            if (enabled) menu.AddItem(content, false, fn);
            else menu.AddDisabledItem(content);
        }

        public void DrawChannelControllers()
        {
            // Outside the foldout: a widget the parser skipped is exactly what you are looking for
            // when you fold this open wondering where a control went.
            var unsupported = csoundUnity != null ? csoundUnity.unsupportedWidgets : null;
            if (unsupported != null && unsupported.Count > 0)
            {
                EditorGUILayout.HelpBox(
                    $"This csd uses {string.Join(", ", unsupported)}, which CsoundUnity does not build " +
                    $"a control for. The csd runs as written — only the control is missing here and " +
                    $"in a generated UI.", MessageType.Info);
            }

            m_drawChannels.boolValue = EditorGUILayout.Foldout(m_drawChannels.boolValue,
                new GUIContent("Control Channels",
                    "Every channel the Cabbage block declares, with its range and its current " +
                    "value. Right click this header to copy them all to the clipboard, or to " +
                    "paste a set back in. Works in play mode too."), true);
            DrawChannelsContextMenu(GUILayoutUtility.GetLastRect());

            if (m_drawChannels.boolValue)
            {
                if (m_channelControllers.arraySize < 1)
                {
                    EditorGUILayout.HelpBox("No Control Channels available", MessageType.None);
                    return;
                }

                EditorGUILayout.HelpBox("Control Channels", MessageType.None);
                DrawOutOfRangeWarning();
                var definitions = csoundUnity != null ? csoundUnity.channels : null;
                if (m_channelControllers != null)
                    for (int i = 0; i < m_channelControllers.arraySize; i++)
                    {
                        var cc = m_channelControllers.GetArrayElementAtIndex(i);
                        var chanValue = cc.FindPropertyRelative("value");
                        var definition = definitions != null && i < definitions.Count ? definitions[i] : null;
                        var text = definition?.text ?? cc.FindPropertyRelative("text").stringValue;
                        var channel = definition?.channel ?? cc.FindPropertyRelative("channel").stringValue;
                        string label = text.Length > 3 ? text : channel;
                        var type = definition?.type ?? cc.FindPropertyRelative("type").stringValue;

                        var outOfRange = definition != null && definition.IsOutOfRange(chanValue.floatValue);
                        var colorBefore = GUI.color;
                        if (outOfRange) GUI.color = new Color(1f, 0.82f, 0.35f);

                        if (type == "nslider")
                        {
                            var min = definition?.min ?? cc.FindPropertyRelative("min").floatValue;
                            var max = definition?.max ?? cc.FindPropertyRelative("max").floatValue;
                            var increment = definition?.increment ?? cc.FindPropertyRelative("increment").floatValue;

                            // FloatField (not Delayed) so that dragging the label gives real-time
                            // feedback, matching the UI component behaviour.
                            EditorGUI.BeginChangeCheck();
                            var newValue = EditorGUILayout.FloatField(new GUIContent(label, channel), chanValue.floatValue);
                            if (EditorGUI.EndChangeCheck())
                            {
                                if (increment > 1e-5f)
                                    newValue = min + Mathf.Round((newValue - min) / increment) * increment;
                                newValue = Mathf.Clamp(newValue, min, max);
                                chanValue.floatValue = newValue;
                                if (Application.isPlaying && csoundUnity != null)
                                    csoundUnity.SetChannel(channel, chanValue.floatValue);
                            }
                        }
                        else if (type == "encoder")
                        {
                            var increment = definition?.increment ?? cc.FindPropertyRelative("increment").floatValue;

                            // Encoder: unbounded FloatField — no min/max clamp.
                            // Dragging the label increments/decrements by the encoder's step size.
                            EditorGUI.BeginChangeCheck();
                            var newValue = EditorGUILayout.FloatField(new GUIContent(label, channel), chanValue.floatValue);
                            if (EditorGUI.EndChangeCheck())
                            {
                                if (increment > 1e-5f)
                                    newValue = Mathf.Round(newValue / increment) * increment;
                                chanValue.floatValue = newValue;
                                if (Application.isPlaying && csoundUnity != null)
                                    csoundUnity.SetChannel(channel, chanValue.floatValue);
                            }
                        }
                        else if (type == "hrange" || type == "vrange")
                        {
                            var minChan   = channel;
                            var maxChan   = definition?.channelY ?? cc.FindPropertyRelative("channelY").stringValue;
                            var absMin    = definition?.min ?? cc.FindPropertyRelative("min").floatValue;
                            var absMax    = definition?.max ?? cc.FindPropertyRelative("max").floatValue;
                            var value2    = cc.FindPropertyRelative("value2");
                            var increment = definition?.increment ?? cc.FindPropertyRelative("increment").floatValue;

                            EditorGUILayout.LabelField(
                                label.Length > 3 ? label : $"{minChan} / {maxChan}",
                                EditorStyles.boldLabel);

                            // In play mode read the live channel values from Csound so the
                            // inspector reflects what the UI component is actually sending,
                            // not the potentially-stale serialized defaults.
                            float minV = Application.isPlaying && csoundUnity != null
                                ? (float)csoundUnity.GetChannel(minChan)
                                : chanValue.floatValue;
                            float maxV = Application.isPlaying && csoundUnity != null
                                ? (float)csoundUnity.GetChannel(maxChan)
                                : value2.floatValue;

                            // Defensive clamp/snap BEFORE BeginChangeCheck so these
                            // normalisation steps never trigger a spurious change detection.
                            if (increment > 1e-5f)
                            {
                                minV = absMin + Mathf.Round((minV - absMin) / increment) * increment;
                                maxV = absMin + Mathf.Round((maxV - absMin) / increment) * increment;
                            }
                            // Guard: ensure max >= min before passing to MinMaxSlider
                            // (inverted values cause MinMaxSlider to mutate the refs → GUI.changed loop)
                            minV = Mathf.Clamp(minV, absMin, absMax);
                            maxV = Mathf.Clamp(maxV, minV, absMax);

                            EditorGUI.BeginChangeCheck();
                            EditorGUILayout.MinMaxSlider(ref minV, ref maxV, absMin, absMax);

                            // Read-only float displays — disabled so they cannot trigger GUI.changed.
                            // Explicit rect split guarantees right edge is always flush with the
                            // MinMaxSlider above (BeginHorizontal auto-layout can overflow at small widths).
                            var valRect   = EditorGUILayout.GetControlRect();
                            float gap     = 4f;
                            float halfW   = (valRect.width - gap) * 0.5f;
                            float savedLW = EditorGUIUtility.labelWidth;
                            EditorGUIUtility.labelWidth = Mathf.Min(55f, halfW * 0.45f);
                            EditorGUI.BeginDisabledGroup(true);
                            EditorGUI.FloatField(
                                new Rect(valRect.x, valRect.y, halfW, valRect.height),
                                new GUIContent(minChan), minV);
                            EditorGUI.FloatField(
                                new Rect(valRect.x + halfW + gap, valRect.y, halfW, valRect.height),
                                new GUIContent(maxChan), maxV);
                            EditorGUI.EndDisabledGroup();
                            EditorGUIUtility.labelWidth = savedLW;

                            if (EditorGUI.EndChangeCheck())
                            {
                                // Snap/clamp after genuine user interaction with the slider
                                if (increment > 1e-5f)
                                {
                                    minV = absMin + Mathf.Round((minV - absMin) / increment) * increment;
                                    maxV = absMin + Mathf.Round((maxV - absMin) / increment) * increment;
                                }
                                minV = Mathf.Clamp(minV, absMin, maxV);
                                maxV = Mathf.Clamp(maxV, minV, absMax);

                                chanValue.floatValue = minV;
                                value2.floatValue    = maxV;
                                if (Application.isPlaying && csoundUnity != null)
                                {
                                    csoundUnity.SetChannel(minChan, minV);
                                    csoundUnity.SetChannel(maxChan, maxV);
                                }
                            }
                        }
                        else if (type.Contains("slider"))
                        {
                            var min = definition?.min ?? cc.FindPropertyRelative("min").floatValue;
                            var max = definition?.max ?? cc.FindPropertyRelative("max").floatValue;
                            var skew = definition?.skew ?? cc.FindPropertyRelative("skew").floatValue;
                            var increment = definition?.increment ?? cc.FindPropertyRelative("increment").floatValue;
                            var labelContent = new GUIContent(label, channel);

                            EditorGUI.BeginChangeCheck();
                            float newValue;
                            if (skew > 0f && skew != 1f && GetPowerSliderMethod() != null)
                            {
                                var rect = EditorGUILayout.GetControlRect();
                                newValue = (float)_powerSliderMethod.Invoke(null, new object[] { rect, labelContent, chanValue.floatValue, min, max, 1f / skew });
                            }
                            else
                            {
                                newValue = EditorGUILayout.Slider(labelContent, chanValue.floatValue, min, max);
                            }
                            if (EditorGUI.EndChangeCheck())
                            {
                                if (increment > 1e-5f)
                                {
                                    newValue = min + Mathf.Round((newValue - min) / increment) * increment;
                                    newValue = Mathf.Clamp(newValue, min, max);
                                }
                                chanValue.floatValue = newValue;
                                if (Application.isPlaying && csoundUnity != null)
                                    csoundUnity.SetChannel(channel, chanValue.floatValue);
                            }
                        }
                        else if (type.Contains("combobox"))
                        {
                            EditorGUI.BeginChangeCheck();
                            var options = cc.FindPropertyRelative("options");
                            var strings = new string[options.arraySize];
                            for (var s = 0; s < strings.Length; s++)
                            {
                                strings[s] = options.GetArrayElementAtIndex(s).stringValue;
                                // this Replace is needed because Unity creates sub menus with /
                                // it is ugly seeing fractions like 1/3 as 1\3,
                                // but otherwise it would appear as 1 -> 3
                                strings[s] = strings[s].Replace('/', '\\');
                            }
                            EditorGUILayout.BeginHorizontal();
                            EditorGUILayout.LabelField(channel);
                            chanValue.floatValue = EditorGUILayout.Popup((int)chanValue.floatValue, strings);
                            EditorGUILayout.EndHorizontal();
                            if (EditorGUI.EndChangeCheck() && Application.isPlaying && csoundUnity != null)
                            {
                                var value = Mathf.Clamp((chanValue.floatValue + 1), 1, options.arraySize);
                                csoundUnity.SetChannel(channel, value);
                            }
                        }
                        else if (type.Contains("button"))
                        {
                            if (GUILayout.Button(new GUIContent(label, channel)))
                            {
                                if (Application.isPlaying && csoundUnity != null)
                                {
                                    chanValue.floatValue = chanValue.floatValue == 1 ? 0 : 1;
                                    csoundUnity.SetChannel(channel, chanValue.floatValue);
                                }
                            }
                        }
                        else if (type.Contains("groupbox"))
                        {
                            EditorGUILayout.HelpBox(text, MessageType.None);
                        }
                        else if (type.Contains("checkbox"))
                        {
                            EditorGUI.BeginChangeCheck();
                            chanValue.floatValue = EditorGUILayout.Toggle(new GUIContent(label, channel), chanValue.floatValue == 1 ? true : false) ? 1f : 0f;
                            if (EditorGUI.EndChangeCheck() && Application.isPlaying && csoundUnity != null)
                            {
                                csoundUnity.SetChannel(channel, chanValue.floatValue);
                            }
                        }
                        else if (type == "xypad")
                        {
                            var xchan    = channel;
                            var ychan    = definition?.channelY ?? cc.FindPropertyRelative("channelY").stringValue;
                            var xMin     = definition?.min ?? cc.FindPropertyRelative("min").floatValue;
                            var xMax     = definition?.max ?? cc.FindPropertyRelative("max").floatValue;
                            var yMin     = definition?.minY ?? cc.FindPropertyRelative("minY").floatValue;
                            var yMax     = definition?.maxY ?? cc.FindPropertyRelative("maxY").floatValue;
                            // value2 on the serialized controller, not an editor-side copy. The copy
                            // was seeded once and never re-read, so anything that wrote value2 —
                            // applying a preset, most visibly — moved the data and left the dot behind.
                            var yValue = cc.FindPropertyRelative("value2");

                            EditorGUILayout.LabelField(label.Length > 0 ? label : xchan, EditorStyles.boldLabel);

                            // Reserve square
                            const float padSize = 120f;
                            var rect = GUILayoutUtility.GetRect(padSize, padSize);
                            rect.x    += (EditorGUIUtility.currentViewWidth - padSize) * 0.5f - 14f;
                            rect.width = padSize;

                            // Handle drag
                            var e = Event.current;
                            if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
                            {
                                _xypadDragging.Add(ychan);
                            }
                            if (e.type == EventType.MouseUp)
                            {
                                _xypadDragging.Remove(ychan);
                            }
                            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) &&
                                (rect.Contains(e.mousePosition) || _xypadDragging.Contains(ychan)))
                            {
                                float nx = Mathf.Clamp01((e.mousePosition.x - rect.x) / rect.width);
                                float ny = Mathf.Clamp01(1f - (e.mousePosition.y - rect.y) / rect.height);
                                chanValue.floatValue = Mathf.Lerp(xMin, xMax, nx);
                                yValue.floatValue    = Mathf.Lerp(yMin, yMax, ny);
                                e.Use();
                                if (Application.isPlaying && csoundUnity != null)
                                {
                                    csoundUnity.SetChannel(xchan, chanValue.floatValue);
                                    csoundUnity.SetChannel(ychan, yValue.floatValue);
                                }
                            }
                            EditorGUIUtility.AddCursorRect(rect, MouseCursor.MoveArrow);

                            // While playing, follow Csound rather than our own copies, so the pad
                            // tracks a CsoundUnityXYPad in the scene. The Y side could not: its
                            // channel name is the controller's channelY, which ChannelsIndex does
                            // not key on, so nothing ever wrote a serialized value for it and the
                            // dot stayed at value2. Skipped mid-drag, where this editor is the one
                            // driving.
                            if (Application.isPlaying && csoundUnity != null && csoundUnity.IsInitialized
                                && !_xypadDragging.Contains(ychan))
                            {
                                chanValue.floatValue = (float)csoundUnity.GetChannel(xchan);
                                yValue.floatValue    = (float)csoundUnity.GetChannel(ychan);
                            }

                            EditorGUI.DrawRect(rect, new Color(0.13f, 0.13f, 0.13f));
                            EditorGUI.DrawRect(new Rect(rect.x,        rect.y,        rect.width, 1),         new Color(0.4f, 0.4f, 0.4f));
                            EditorGUI.DrawRect(new Rect(rect.x,        rect.yMax - 1, rect.width, 1),         new Color(0.4f, 0.4f, 0.4f));
                            EditorGUI.DrawRect(new Rect(rect.x,        rect.y,        1, rect.height),        new Color(0.4f, 0.4f, 0.4f));
                            EditorGUI.DrawRect(new Rect(rect.xMax - 1, rect.y,        1, rect.height),        new Color(0.4f, 0.4f, 0.4f));
                            EditorGUI.DrawRect(new Rect(rect.x, rect.y + rect.height * 0.5f, rect.width, 1),  new Color(0.28f, 0.28f, 0.28f));
                            EditorGUI.DrawRect(new Rect(rect.x + rect.width * 0.5f, rect.y, 1, rect.height),  new Color(0.28f, 0.28f, 0.28f));

                            var axisStyle = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = new Color(0.5f, 0.5f, 0.5f) } };
                            GUI.Label(new Rect(rect.xMax - 30, rect.yMax - 14, 30, 14), xchan, axisStyle);
                            GUI.Label(new Rect(rect.x + 2, rect.y + 2, 30, 14), ychan, axisStyle);

                            float nx2 = xMax > xMin ? (chanValue.floatValue - xMin) / (xMax - xMin) : 0;
                            float ny2 = yMax > yMin ? (yValue.floatValue - yMin) / (yMax - yMin) : 0;
                            float dx  = rect.x + Mathf.Clamp01(nx2) * rect.width;
                            float dy  = rect.y + (1f - Mathf.Clamp01(ny2)) * rect.height;

                            EditorGUI.DrawRect(new Rect(rect.x, dy - 0.5f, rect.width, 1), new Color(0.2f, 0.8f, 1f, 0.25f));
                            EditorGUI.DrawRect(new Rect(dx - 0.5f, rect.y, 1, rect.height), new Color(0.2f, 0.8f, 1f, 0.25f));
                            EditorGUI.DrawRect(new Rect(dx - 5, dy - 5, 10, 10), new Color(0.2f, 0.8f, 1f));

                            EditorGUILayout.BeginHorizontal();
                            EditorGUI.BeginDisabledGroup(true);
                            EditorGUILayout.FloatField(xchan, chanValue.floatValue);
                            EditorGUILayout.FloatField(ychan, yValue.floatValue);
                            EditorGUI.EndDisabledGroup();
                            EditorGUILayout.EndHorizontal();
                        }
                        else if (type == "vmeter" || type == "hmeter")
                        {
                            // Read only: the orchestra writes this channel with chnset, nothing here does. The live
                            // value stays in a local and is never copied into the serialized one, which would dirty
                            // the component for a number that means nothing outside play mode.
                            var min = definition?.min ?? cc.FindPropertyRelative("min").floatValue;
                            var max = definition?.max ?? cc.FindPropertyRelative("max").floatValue;

                            var live = Application.isPlaying && csoundUnity != null && csoundUnity.IsInitialized
                                ? (float)csoundUnity.GetChannel(channel)
                                : chanValue.floatValue;
                            var fill = max - min != 0 ? Mathf.Clamp01((live - min) / (max - min)) : 0f;

                            // The caption as written, not the length heuristic the sliders use: a meter called "RMS"
                            // would fall through it and show its channel name instead.
                            var meterLabel = text.Length > 0 ? text : channel;

                            var row = EditorGUILayout.GetControlRect();

                            if (Event.current.type == EventType.Repaint)
                            {
                                var labelW = Mathf.Min(EditorGUIUtility.labelWidth, Mathf.Max(0f, row.width - 40f));
                                var left   = new Rect(row.x, row.y, labelW, row.height);
                                var bar    = new Rect(row.x + labelW, row.y,
                                                      Mathf.Max(1f, row.width - labelW), row.height);

                                EditorGUI.LabelField(left, new GUIContent(meterLabel, channel));

                                EditorGUI.DrawRect(bar, new Color(0.15f, 0.15f, 0.15f));
                                if (fill > 0f)
                                {
                                    var colour = fill < 0.7f ? new Color(0.20f, 0.65f, 0.30f) :
                                                 fill < 0.9f ? new Color(0.85f, 0.65f, 0.10f) :
                                                               new Color(0.85f, 0.20f, 0.10f);
                                    EditorGUI.DrawRect(new Rect(bar.x, bar.y + 1,
                                                                Mathf.Max(1f, bar.width * fill), bar.height - 2), colour);
                                }

                                GUI.Label(new Rect(bar.x, bar.y, Mathf.Max(1f, bar.width - 4f), bar.height),
                                          $"{live:F3}  ({channel})", MeterNumberStyle);
                            }
                        }
                        else if (type.Contains("label"))
                        {
                            EditorGUILayout.LabelField(label);
                        }

                        GUI.color = colorBefore;
                    }
            }
        }

        void EnvironmentSettingAddCallback(ReorderableList list)
        {
            list.serializedProperty.arraySize++;
            var addedElement = list.serializedProperty.GetArrayElementAtIndex(list.serializedProperty.arraySize - 1);
            addedElement.FindPropertyRelative("foldout").boolValue = true;
        }

        float EnvironmentSettingsHeightCallback(int index)
        {
            var margin = 2;
            return m_enviromentSettings.GetArrayElementAtIndex(index).FindPropertyRelative("foldout").boolValue ?
                5 * EditorGUIUtility.singleLineHeight + margin * 4 :
                EditorGUIUtility.singleLineHeight;
        }

        void DrawEnvListItems(Rect rect, int index, bool isActive, bool isFocused)
        {
            var elem = envList.serializedProperty.GetArrayElementAtIndex(index);
            var platform = elem.FindPropertyRelative("platform");
            var envType = elem.FindPropertyRelative("type");
            var baseFolder = elem.FindPropertyRelative("baseFolder");
            var suffix = elem.FindPropertyRelative("suffix");
            var foldout = elem.FindPropertyRelative("foldout");
            DrawEnvironmentSettingContextMenu(rect, csoundUnity.environmentSettings[index], index);

            var h = EditorGUIUtility.singleLineHeight;
            var margin = 2;

            var descr = csoundUnity.environmentSettings[index].GetPathDescriptor(m_showRuntimeEnvironmentPath.boolValue);
            var path = csoundUnity.environmentSettings[index].GetPath(m_showRuntimeEnvironmentPath.boolValue);

            EditorGUI.indentLevel++;
            {
                foldout.boolValue = EditorGUI.Foldout(new Rect(rect.x, rect.y, 10, h), foldout.boolValue, "", false);
                if (GUI.Button(new Rect(rect.x + 25, rect.y, rect.width - 27, h), new GUIContent(descr, path)))
                {
                    EditorUtility.RevealInFinder(path);
                }

                if (foldout.boolValue)
                {
                	EditorGUI.BeginChangeCheck();
                    EditorGUI.PropertyField(
                        new Rect(rect.x, rect.y + h + margin, rect.width, h),
                        platform
                        );
                    EditorGUI.PropertyField(
                        new Rect(rect.x, rect.y + h * 2 + margin * 2, rect.width, h),
                        envType
                        );
                    EditorGUI.PropertyField(
                        new Rect(rect.x, rect.y + h * 3 + margin * 3, rect.width, h),
                        baseFolder
                        );
                    EditorGUI.PropertyField(
                        new Rect(rect.x, rect.y + h * 4 + margin * 4, rect.width, h),
                        suffix
                        );
                        
                    if (EditorGUI.EndChangeCheck())
	                {
	                    // for the WebGL platform we need to scan the folders for the files to be loaded
	                    // this because WebGL cannot read from a path at runtime
	                    // The suggested folder to use is the StreamingAssets folder, that keeps the files intact.
	                    // We will make the files available to Csound on creation, copying them from the paths
	
	                    // we need to force one update of the serialized properties to get the updated value
	                    serializedObject.ApplyModifiedProperties();
	
	                    if (((SupportedPlatform)platform.intValue) == SupportedPlatform.WebGL)
	                    {
	                        if (((EnvironmentPathOrigin)baseFolder.intValue) == EnvironmentPathOrigin.StreamingAssets)
	                        {
	                            // update the list of the required assets for WebGL
	                            csoundUnity.webGLAssetsList = ScanWebGLAssets();
	                        }
	                        else
	                        {
	                            Debug.LogWarning("CsoundUnity can read files from the StreamingAssets folder only." +
	                                "When built, the files inside the StreamingAssets folder will remain the same and the folder will be copied as is in the build. " +
	                                "The other files will be compressed in the wasm archive, so not readable by Csound or javascript, but only via Unity WebRequests.");
	                            // clear the list when the baseFolder is not StreamingAssets
	                            csoundUnity.webGLAssetsList = new List<string>();
	                        }
	                    }
	                }
                }
            }
            EditorGUI.indentLevel--;
        }

        void DrawEnvHeader(Rect rect)
        {
            m_showRuntimeEnvironmentPath.boolValue = EditorGUI.Toggle(rect, "Runtime paths", m_showRuntimeEnvironmentPath.boolValue);
        }

        void DrawEnvironmentSettingContextMenu(Rect rect, object settings, int index)
        {
            var current = Event.current;

            if (rect.Contains(current.mousePosition) && current.type == EventType.ContextClick)
            {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("Copy"), false, CopyEnvSetting, settings);
                menu.AddItem(new GUIContent("Paste"), false, PasteEnvSetting, index);
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Copy all Settings"), false, CopyEnvSettings);
                menu.AddItem(new GUIContent("Paste all Settings"), false, PasteEnvSettings);
                menu.ShowAsContext();
                current.Use();
            }
        }

        void CopyEnvSetting(object setting)
        {
            var data = setting as EnvironmentSettings;
            EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(data);
            //Debug.Log($"Copied {JsonUtility.ToJson(data)}");
        }

        void PasteEnvSetting(object settingIndex)
        {
            if (string.IsNullOrWhiteSpace(EditorGUIUtility.systemCopyBuffer)) return;
            var clipboardData = JsonUtility.FromJson<EnvironmentSettings>(EditorGUIUtility.systemCopyBuffer);
            if (clipboardData == null) return;

            csoundUnity.environmentSettings[(int)settingIndex] = clipboardData;
            //Debug.Log($"Pasted {JsonUtility.ToJson(clipboardData)}");
        }

        void CopyEnvSettings()
        {
            var container = new EnvironmentSettingsContainer
            {
                environmentSettings = csoundUnity.environmentSettings
            };
            EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(container);
        }

        void PasteEnvSettings()
        {
            if (string.IsNullOrWhiteSpace(EditorGUIUtility.systemCopyBuffer)) return;
            var clipboardData = JsonUtility.FromJson<EnvironmentSettingsContainer>(EditorGUIUtility.systemCopyBuffer);
            if (clipboardData == null) return;
            csoundUnity.environmentSettings = clipboardData.environmentSettings;
        }

        /// <summary>
        /// An utility class to be able to serialize the environmentSettings list
        /// </summary>
        class EnvironmentSettingsContainer
        {
            public List<EnvironmentSettings> environmentSettings;
        }

        void DrawPresets()
        {
            m_drawPresets.boolValue = EditorGUILayout.Foldout(m_drawPresets.boolValue,
                new GUIContent("Presets",
                    "Saved sets of control channel values, as a ScriptableObject asset or as JSON. " +
                    "A preset carries values only: the channel definitions stay the csd's."), true);
            if (m_drawPresets.boolValue)
            {
                if (!_presetsInitialized)
                    UpdateAssignablePresets();
                EditorGUILayout.HelpBox($"CURRENT PRESET: {m_currentPresetName.stringValue}", MessageType.None);
                DrawPresetOnStart();
                EditorGUILayout.Space();

                EditorGUI.indentLevel++;

                DrawPresetLoad();

                EditorGUILayout.Space();

                DrawPresetsSave();

                EditorGUILayout.Space();

                DrawPresetsImport();

                EditorGUI.indentLevel--;
            }
        }

        private void DrawPresetOnStart()
        {
            var current = m_currentPreset.objectReferenceValue as CsoundUnityPreset;
            var label = new GUIContent("Preset on start", "Applied when Csound starts. You can also pick a preset below.");
            var rect = EditorGUILayout.GetControlRect();
            label = EditorGUI.BeginProperty(rect, label, m_currentPreset);
            var candidate = (CsoundUnityPreset)EditorGUI.ObjectField(rect, label, current,
                typeof(CsoundUnityPreset), false);
            if (candidate != current && TryAssignStartupPreset(candidate))
                current = candidate;
            EditorGUI.EndProperty();

            var warning = _presetWarning ?? (current == null ? null :
                PresetMismatchMessage(current.presetName, current.csoundFileName));
            if (warning != null)
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
        }

        private bool TryAssignStartupPreset(CsoundUnityPreset preset)
        {
            _presetWarning = preset == null ? null :
                PresetMismatchMessage(preset.presetName, preset.csoundFileName);
            if (preset != null && PresetIsRefused(preset.csoundFileName))
                return false;

            m_currentPreset.objectReferenceValue = preset;
            return true;
        }

        /// <summary>
        /// A preset saved for another csd is refused: it belongs to another instrument, and its
        /// values would mean something else here.
        /// </summary>
        private bool PresetIsRefused(string presetCsdName) =>
            presetCsdName != m_csoundFileName.stringValue;

        private string PresetMismatchMessage(string presetName, string presetCsdName) =>
            PresetIsRefused(presetCsdName)
                ? $"Preset '{presetName}' was saved for '{presetCsdName}'. " +
                  $"This component uses '{m_csoundFileName.stringValue}'."
                : null;

        /// <summary>
        /// Returns the absolute path of the folder that contains the assigned CSD asset,
        /// or an empty string when no CSD asset is assigned (e.g. the CSD was loaded from a
        /// string via LoadCsdFromString, so there is no asset to derive a folder from).
        /// </summary>
        private string GetCsdPath()
        {
            if (csoundUnity == null || csoundUnity.csoundAsset == null) return string.Empty;
            var assetPath = AssetDatabase.GetAssetPath(csoundUnity.csoundAsset);
            if (string.IsNullOrEmpty(assetPath)) return string.Empty;
            var directoryPath = Path.GetDirectoryName(assetPath);
            return string.IsNullOrEmpty(directoryPath) ? string.Empty : Path.GetFullPath(directoryPath);
        }

        /// <summary>
        /// Returns the absolute path of the "Presets" folder next to the assigned CSD asset,
        /// creating it if it does not exist. Empty string when no CSD asset is assigned.
        /// </summary>
        private string GetPresetsFolder()
        {
            var csdPath = GetCsdPath();
            if (string.IsNullOrEmpty(csdPath)) return string.Empty;
            var presetsFolder = Path.GetFullPath(Path.Combine(csdPath, "Presets"));
            if (!Directory.Exists(presetsFolder)) Directory.CreateDirectory(presetsFolder);
            return presetsFolder;
        }

        /// <summary>
        /// Where a ScriptableObject preset's JSON copy should be written: the current Load folder
        /// if one is set, otherwise alongside the asset itself.
        /// <para>
        /// Shared by the per-preset button and the bulk one so the two cannot disagree about
        /// where a converted preset lands.
        /// </para>
        /// </summary>
        private string PresetJsonDestination(CsoundUnityPreset preset)
        {
            if (!string.IsNullOrWhiteSpace(m_currentPresetLoadFolder.stringValue))
                return m_currentPresetLoadFolder.stringValue;

            var projectRoot = Application.dataPath.Substring(0, Application.dataPath.Length - "Assets".Length);
            return Path.GetDirectoryName(Path.Combine(projectRoot, AssetDatabase.GetAssetPath(preset)));
        }

        /// <summary>
        /// Folder picker for the plain-string import folders, which are editor-only and not
        /// serialized. Same contract as the <see cref="SerializedProperty"/> overload: cancelling
        /// leaves the value alone, and the dialog opens somewhere predictable.
        /// </summary>
        /// <returns><c>true</c> when the user picked a folder.</returns>
        private static bool BrowseForFolder(ref string folder, string title, string fallbackStart)
        {
            var start = folder;
            if (string.IsNullOrWhiteSpace(start)) start = fallbackStart;
            if (string.IsNullOrWhiteSpace(start)) start = Application.dataPath;

            var picked = EditorUtility.OpenFolderPanel(title, start, "");
            if (string.IsNullOrEmpty(picked)) return false;

            folder = picked;
            return true;
        }

        /// <summary>
        /// Label for the "next to the CSD" shortcut. The tooltip spells out the folder it will
        /// actually select, so the button does not have to explain itself in its own name.
        /// <para>
        /// Builds the path by hand rather than calling <see cref="GetPresetsFolder"/>: that one
        /// creates the folder, which is not something a tooltip should do.
        /// </para>
        /// </summary>
        private GUIContent PresetsBesideCsdLabel()
        {
            var csd = GetCsdPath();
            var tip = string.IsNullOrEmpty(csd)
                ? "Unavailable: this instance has no CSD asset — the CSD was loaded from a string, " +
                  "so there is no folder to sit next to."
                : $"Use the Presets folder that sits next to the CSD, creating it if needed:\n" +
                  $"{Path.Combine(csd, "Presets")}\n\n" +
                  "This is where a newly assigned CSD points by default, so it is the way back " +
                  "after browsing somewhere else.";
            return new GUIContent("Next to Csd", tip);
        }

        /// <summary>
        /// Opens a folder picker for one of the preset folder properties, starting from wherever
        /// that property currently points, or from the CSD's own folder when it is unset.
        /// <para>
        /// Cancelling leaves the property untouched: <c>OpenFolderPanel</c> returns an empty
        /// string then, and assigning it straight through would silently wipe the folder the user
        /// already had.
        /// </para>
        /// </summary>
        private void BrowseForPresetFolder(SerializedProperty folder, string title)
        {
            // Start where the property already points; failing that next to the CSD, and failing
            // that in the project. Passing an empty path leaves the dialog wherever the OS last
            // was, which is unpredictable.
            var start = folder.stringValue;
            if (string.IsNullOrWhiteSpace(start)) start = GetCsdPath();
            if (string.IsNullOrWhiteSpace(start)) start = Application.dataPath;

            var picked = EditorUtility.OpenFolderPanel(title, start, "");
            if (string.IsNullOrEmpty(picked)) return;   // cancelled — keep what we had

            folder.stringValue = picked;

            // Write the value through immediately rather than waiting for the
            // ApplyModifiedProperties at the end of OnInspectorGUI. OpenFolderPanel is modal and
            // was opened mid-layout, so Unity may abandon the rest of this GUI pass on return —
            // and then the assignment above would be silently discarded.
            folder.serializedObject.ApplyModifiedProperties();

            RefreshPresets();
        }

        /// <summary>Draws the same folder shortcuts for Load and Save, keeping their destinations separate.</summary>
        private void DrawPresetFolderButtons(SerializedProperty folder, bool loading)
        {
            var browseTooltip = loading ? "Pick any folder to load presets from." : "Pick any folder to save presets into.";
            var browseTitle = loading ? "Select the folder to load presets from" : "Select the folder to save presets into";
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Browse\u2026", browseTooltip)))
            {
                BrowseForPresetFolder(folder, browseTitle);
            }
            if (GUILayout.Button(new GUIContent("DataPath",
                    $"The project's Assets folder:\n{Application.dataPath}\n\n" +
                    "Editor-side storage. It does not exist as such in a build, so presets " +
                    "kept here are for authoring rather than for shipping.")))
            {
                folder.stringValue = Application.dataPath;
                RefreshPresets();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Persistent Data Path",
                    $"A writable folder that exists on every platform and survives app " +
                    $"updates:\n{Application.persistentDataPath}\n\n" +
                    "The right place for presets a build needs to read or write at runtime.")))
            {
                folder.stringValue = Application.persistentDataPath;
                RefreshPresets();
            }
            if (GUILayout.Button(new GUIContent("StreamingAssets",
                    $"Shipped with the build, read-only:\n{Application.streamingAssetsPath}\n\n" +
                    "On Android this lives inside the compressed APK and cannot be read as a " +
                    "plain file — see Documentation~/loading_external_files.md.")))
            {
                folder.stringValue = Application.streamingAssetsPath;
                RefreshPresets();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(csoundUnity == null || csoundUnity.csoundAsset == null);
            if (GUILayout.Button(PresetsBesideCsdLabel()))
            {
                var presets = GetPresetsFolder();
                if (!string.IsNullOrEmpty(presets))
                {
                    folder.stringValue = presets;
                    folder.serializedObject.ApplyModifiedProperties();
                    RefreshPresets();
                }
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawPresetLoad()
        {
            m_drawPresetsLoad.boolValue = EditorGUILayout.Foldout(m_drawPresetsLoad.boolValue,
                new GUIContent("LOAD", "Apply a saved preset to this instance."), true);

            if (m_drawPresetsLoad.boolValue)
            {
                EditorGUI.indentLevel--;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Load a Preset", EditorStyles.helpBox);
                if (GUILayout.Button(new GUIContent("Refresh List",
                        "Rescan the folder for presets. Useful after adding or removing files " +
                        "outside Unity.")))
                {
                    UpdateAssignablePresets();
                }
                EditorGUILayout.EndHorizontal();
                DrawPresetFolderButtons(m_currentPresetLoadFolder, loading: true);
                var relativeToAssetsPath = ExtractAssetsFolderFromPath(m_currentPresetLoadFolder);
                var fullPath = m_currentPresetLoadFolder.stringValue;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent($"Load from Folder: {relativeToAssetsPath}", $"{fullPath}"), EditorStyles.helpBox);
                if (GUILayout.Button(new GUIContent("Show", "Reveal this folder in the system file browser.")))
                {
                    EditorUtility.RevealInFinder(fullPath);
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.Space();

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Assignable Presets:", EditorStyles.boldLabel);
                _assignablePresetsSpace = EditorGUILayout.IntSlider(_assignablePresetsSpace, 3, 20);
                var spaceSliderRect = GUILayoutUtility.GetLastRect();
                GUI.Label(spaceSliderRect, new GUIContent("",
                    "Most rows to show before the list starts scrolling. The list shrinks to fit " +
                    "when it holds fewer than this."));

                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space();

                // Grow with the content, up to the slider's value — which is a maximum, not a
                // fixed size. Reserving the full height regardless left a large empty box
                // whenever there were few presets, or none at all.
                const float rowHeight = 21f;
                var contentRows = 2 + _assignablePresets.Count + _jsonPresetsPaths.Length; // 2 headers
                var visibleRows = Mathf.Clamp(contentRows, 1, Mathf.Max(1, _assignablePresetsSpace));
                presetsScrollPos = EditorGUILayout.BeginScrollView(presetsScrollPos,
                    GUILayout.Height(Mathf.Min(rowHeight * visibleRows, 420f)));

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"ScriptableObject Presets: ({_assignablePresets.Count})", EditorStyles.boldLabel);
                EditorGUI.BeginDisabledGroup(_assignablePresets.Count == 0);
                if (GUILayout.Button(new GUIContent("All To JSON",
                        "Write every ScriptableObject preset above out as JSON, each to the same " +
                        "place its own 'To JSON' button would use."), GUILayout.Width(90)))
                {
                    if (EditorUtility.DisplayDialog("Convert presets to JSON",
                            $"Write {_assignablePresets.Count} preset(s) as JSON?\n\n" +
                            "Existing files are not overwritten — a uniquely named copy is created " +
                            "instead, so converting twice leaves duplicates behind.",
                            "Convert", "Cancel"))
                    {
                        foreach (var preset in _assignablePresets)
                            CsoundUnity.SavePresetAsJSON(preset, PresetJsonDestination(preset));
                        Debug.Log($"[CsoundUnity] Converted {_assignablePresets.Count} preset(s) to JSON.");
                        RefreshPresets();
                    }
                }
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndHorizontal();

                foreach (var preset in _assignablePresets)
                {
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button(new GUIContent(preset.presetName, $"{AssetDatabase.GetAssetPath(preset)}")))
                    {
                        SetPreset(preset);
                    }
                    if (GUILayout.Button(new GUIContent("To JSON",
                            "Write this preset out as a .json file, portable and readable outside " +
                            "Unity. Goes to the Load folder, or next to the asset if none is set."),
                            GUILayout.Width(80)))
                    {
                        CsoundUnity.SavePresetAsJSON(preset, PresetJsonDestination(preset));
                        RefreshPresets();
                    }
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.LabelField($"JSON Presets: ({_jsonPresetsPaths.Length})", EditorStyles.boldLabel);
                foreach (var path in _jsonPresetsPaths)
                {
                    EditorGUILayout.BeginHorizontal();

                    var isGlobal = IsGlobalPreset(path);
                    var tooltip = isGlobal ? $"Restores the whole component, including its CSD.\n{path}" : path;
                    if (GUILayout.Button(new GUIContent(Path.GetFileNameWithoutExtension(path), tooltip)))
                    {
                        LoadPreset(path);
                    }
                    if (!isGlobal)
                    {
                        if (GUILayout.Button(new GUIContent("To SO",
                                "Convert this .json into a ScriptableObject asset, so it can be " +
                                "referenced directly from the inspector."), GUILayout.Width(80)))
                        {
                            csoundUnity.ConvertPresetToScriptableObject(path, Path.GetDirectoryName(path));
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.EndScrollView();
                EditorGUI.indentLevel++;
            }
        }

        private void DrawPresetsSave()
        {
            m_drawPresetsSave.boolValue = EditorGUILayout.Foldout(m_drawPresetsSave.boolValue,
                new GUIContent("SAVE", "Write the current channel values out as a new preset."), true);

            if (m_drawPresetsSave.boolValue)
            {
                EditorGUI.indentLevel--;
                EditorGUILayout.LabelField("Save a Preset", EditorStyles.helpBox);

                EditorGUI.indentLevel--;
                DrawPresetFolderButtons(m_currentPresetSaveFolder, loading: false);


                EditorGUILayout.Space();

                var relativeToAssetsPath = ExtractAssetsFolderFromPath(m_currentPresetSaveFolder);
                var fullPath = m_currentPresetSaveFolder.stringValue;

                EditorGUI.indentLevel++;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent($"Save Folder: {relativeToAssetsPath}", $"{fullPath}"), EditorStyles.helpBox);// $"Save Folder: {m_currentPresetSaveFolder.stringValue}");
                if (GUILayout.Button(new GUIContent("Show", "Reveal this folder in the system file browser.")))
                {
                    EditorUtility.RevealInFinder(fullPath);
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.Space();
                _presetName = EditorGUILayout.TextField("Preset Name: ", _presetName);

                EditorGUI.indentLevel--;

                EditorGUILayout.Space();
                if (GUILayout.Button(new GUIContent("Save Preset as ScriptableObject",
                        "Store the current channel values as a project asset, referenceable from " +
                        "the inspector. Editor only.")))
                {
                    csoundUnity.SavePresetAsScriptableObject(_presetName, fullPath);
                    RefreshPresets();
                }
                if (GUILayout.Button(new GUIContent("Save Preset As JSON",
                        "Store the current channel values as a .json file. Readable at runtime " +
                        "and outside Unity.")))
                {
                    csoundUnity.SavePresetAsJSON(_presetName, fullPath);
                    RefreshPresets();
                }
                if (GUILayout.Button(new GUIContent("Save Global Preset as JSON",
                        "Store the whole CsoundUnity component as .json, not just its channel " +
                        "values. Applying one overwrites this instance's settings.")))
                {
                    csoundUnity.SaveGlobalPreset(_presetName, fullPath);
                    RefreshPresets();
                }

                EditorGUI.indentLevel++;
                EditorGUI.indentLevel++;
            }
        }

        private void DrawPresetsImport()
        {
            m_drawPresetsImport.boolValue = EditorGUILayout.Foldout(m_drawPresetsImport.boolValue,
                new GUIContent("IMPORT", "Import Cabbage snapshots for this instance's CSD."), true);
            if (!m_drawPresetsImport.boolValue) return;

            var csdPath = csoundUnity.csoundAsset != null
                ? AssetDatabase.GetAssetPath(csoundUnity.csoundAsset) : string.Empty;
            if (string.IsNullOrEmpty(csdPath))
            {
                EditorGUILayout.HelpBox("Assign a CSD asset before importing its snapshots.", MessageType.Info);
                return;
            }
            var csdFolder = GetCsdPath();
            if (_presetImportCsdPath != csdPath)
            {
                _presetImportCsdPath = csdPath;
                _presetImportFile = null;
                _currentPresetImportFolder = csdFolder;
                _currentPresetImportFolderSave = csdFolder;
            }
            var csdName = Path.GetFileNameWithoutExtension(csdPath);
            EditorGUILayout.LabelField("Import for CSD", Path.GetFileName(csdPath));
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Snapshots folder", GUILayout.Width(150));
            if (GUILayout.Button("Browse..."))
            {
                if (BrowseForFolder(ref _currentPresetImportFolder, "Select the snapshots folder", csdFolder))
                    _presetImportFile = null;
            }
            if (GUILayout.Button("Csd Folder"))
            {
                _currentPresetImportFolder = csdFolder;
                _presetImportFile = null;
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox(_currentPresetImportFolder ?? "", MessageType.None);
            var snapPath = string.IsNullOrEmpty(_presetImportFile)
                ? Path.Combine(_currentPresetImportFolder, csdName + ".snaps") : _presetImportFile;
            EditorGUILayout.LabelField("Snapshots file", Path.GetFileName(snapPath));
            if (GUILayout.Button(new GUIContent("Choose .snaps file...",
                    "Explicitly associate another snapshot file with the current CSD.")))
            {
                var chosen = EditorUtility.OpenFilePanel("Choose snapshots for " + csdName,
                    _currentPresetImportFolder, "snaps");
                if (!string.IsNullOrEmpty(chosen))
                {
                    _presetImportFile = chosen;
                    snapPath = chosen;
                }
            }
            EditorGUILayout.HelpBox("Snapshots: " + snapPath, MessageType.None);
            if (!File.Exists(snapPath))
                EditorGUILayout.HelpBox("No matching snapshots file found. Choose the folder containing " +
                    csdName + ".snaps, or explicitly choose another file for this CSD.", MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Destination base folder", GUILayout.Width(150));
            if (GUILayout.Button("Browse..."))
                BrowseForFolder(ref _currentPresetImportFolderSave, "Select the destination base folder", csdFolder);
            if (GUILayout.Button(new GUIContent("Next to Csd", csdFolder)))
                _currentPresetImportFolderSave = csdFolder;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox(_currentPresetImportFolderSave ?? "", MessageType.None);
            _presetImportSubfolder = EditorGUILayout.TextField(
                new GUIContent("Subfolder", "Relative folder, for example Presets or Presets/Imported. Leave empty to use the base."),
                _presetImportSubfolder);
            EditorGUILayout.LabelField("CSD subfolder", csdName);
            var validDestination = TryGetSnapshotImportDestination(
                _currentPresetImportFolderSave, _presetImportSubfolder, csdName, out var destination);
            EditorGUILayout.HelpBox(validDestination ? "Save into: " + destination
                : "Choose a destination inside Assets and a relative subfolder without '.' or '..' segments.",
                validDestination ? MessageType.None : MessageType.Warning);

            using (new EditorGUI.DisabledScope(!File.Exists(snapPath) || !validDestination))
            {
                if (GUILayout.Button(new GUIContent("IMPORT", "Import only the displayed snapshot file for this CSD.")))
                {
                    List<CsoundUnityPreset> presets = null;
                    try
                    {
                        presets = CsoundUnity.ParseSnap(csdPath, snapPath);
                        foreach (var preset in presets) CsoundUnity.WritePreset(preset, destination);
                        RefreshPresets();
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError($"[CsoundUnity] Could not import '{snapPath}': {exception.Message}");
                    }
                    finally
                    {
                        if (presets != null)
                            foreach (var preset in presets)
                                if (preset != null && !AssetDatabase.Contains(preset)) DestroyImmediate(preset);
                    }
                }
            }
        }

        private static bool TryGetSnapshotImportDestination(string baseFolder, string subfolder,
            string csdName, out string destination)
        {
            destination = null;
            if (string.IsNullOrWhiteSpace(baseFolder) || string.IsNullOrWhiteSpace(csdName)) return false;
            subfolder = (subfolder ?? "").Replace('\\', '/');
            try
            {
                if (Path.IsPathRooted(subfolder)) return false;
                if (!string.IsNullOrEmpty(subfolder))
                    foreach (var segment in subfolder.Split('/'))
                        if (string.IsNullOrWhiteSpace(segment) || segment == "." || segment == ".." ||
                            segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || segment.Contains(":"))
                            return false;
                var assets = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
                var basePath = Path.GetFullPath(baseFolder).Replace('\\', '/').TrimEnd('/');
                if (basePath != assets && !basePath.StartsWith(assets + "/", StringComparison.Ordinal)) return false;
                var full = Path.GetFullPath(Path.Combine(basePath, subfolder, csdName)).Replace('\\', '/');
                if (!full.StartsWith(assets + "/", StringComparison.Ordinal)) return false;
                destination = "Assets" + full.Substring(assets.Length);
                return true;
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
        }

        private void RefreshPresets()
        {
            AssetDatabase.Refresh();
            EditorUtility.SetDirty(csoundUnity.gameObject);
            Repaint();
            EditorApplication.update += WaitOneFrameToUpdatePresets;
        }

        private static bool IsGlobalPreset(string path) =>
            Regex.IsMatch(Path.GetFileNameWithoutExtension(path),
                Regex.Escape(CsoundUnity.GLOBAL_TAG) + @"(?:_[0-9]+)?\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private void LoadPreset(string path)
        {
            if (IsGlobalPreset(path))
            {
                // A global preset is a whole component, and replacing this one with it is what it
                // is for, so the csd the values were saved against is not a question here.
                _presetWarning = null;
                csoundUnity.LoadGlobalPreset(path);
                return;
            }

            csoundUnity.LoadPreset(path, preset =>
            {
                if (preset != null && !SetPreset(preset))
                    DestroyImmediate(preset);
            });
        }

        private bool SetPreset(CsoundUnityPreset preset)
        {
            if (preset == null || preset.channels == null) return false;
            _presetWarning = PresetMismatchMessage(preset.presetName, preset.csoundFileName);
            if (PresetIsRefused(preset.csoundFileName)) return false;

            if (Application.isPlaying)
            {
                serializedObject.ApplyModifiedProperties();
                Undo.RecordObject(csoundUnity, "Apply Csound preset");
                var applied = csoundUnity.TryApplyPreset(preset);
                if (applied && PrefabUtility.IsPartOfPrefabInstance(csoundUnity))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(csoundUnity);
                serializedObject.Update();
                return applied;
            }

            for (var i = 0; i < m_channelControllers.arraySize; i++)
            {
                var chan = m_channelControllers.GetArrayElementAtIndex(i);
                var name = chan.FindPropertyRelative("channel").stringValue;
                if (string.IsNullOrWhiteSpace(name)) continue;
                foreach (var presetChan in preset.channels)
                {
                    if (presetChan == null || presetChan.channel != name || CsoundUnity.IsButtonChannel(presetChan))
                        continue;

                    chan.FindPropertyRelative("value").floatValue = presetChan.value;
                    if (!string.IsNullOrEmpty(chan.FindPropertyRelative("channelY").stringValue))
                        chan.FindPropertyRelative("value2").floatValue = presetChan.value2;
                }
            }

            m_currentPreset.objectReferenceValue = preset;
            m_currentPresetName.stringValue = preset.presetName;
            return true;
        }

        /// <summary>
        /// Whether a csd saved in an external editor starts a channel scan. On by default, because a
        /// stale channel list is a trap of its own.
        /// <para>
        /// It exists because the scan <b>runs the orchestra</b>, and Csound can take the editor down
        /// from inside a csd that compiles — a variable named after an opcode is enough. Assigning a
        /// csd or pressing Refresh accepts that risk deliberately; a save in another window does not,
        /// and that is the one this switches off. Written in the editor's own preferences rather than
        /// on the component: it is how someone works for the next hour, not what an instance is. Which
        /// also means it is not scoped to this project — EditorPrefs belongs to the user and the Unity
        /// version, so it follows them into every project they open with it.
        /// </para>
        /// </summary>
        private static readonly EditorToggle ScanOnExternalSave =
            new EditorToggle("CsoundUnity.ScanOnExternalSave", fallback: true);

        private void SetCsd(string guid, bool refresh = false)
        {
            serializedObject.ApplyModifiedProperties();
            csoundUnity.SetCsd(guid);
            serializedObject.Update();

            if (refresh)
            {
                m_currentPreset.objectReferenceValue = null;
                m_currentPresetName.stringValue = "";
                serializedObject.ApplyModifiedProperties();
            }

            PrefabUtility.RecordPrefabInstancePropertyModifications(csoundUnity);
            EditorUtility.SetDirty(csoundUnity);

            // The user asked for this csd, so the scan runs whatever the preference says.
            PostSetCsdEditorUpdate(userAsked: true);
        }

        /// <summary>
        /// Runs the editor-only post-processing after a CSD has been loaded or reloaded:
        /// repaints the inspector, schedules a deferred preset refresh, and (outside play
        /// mode) kicks off a background <see cref="CsoundWorker.ScanCsdForChannels"/> so
        /// that audio channel information is updated from a real Csound compilation.
        /// <para>
        /// Called both by <see cref="SetCsd"/> (user-assigned CSD or refresh button) and
        /// by <see cref="OnWatcherCsdChanged"/> (file-system watcher detected a save),
        /// ensuring both code paths stay in sync.
        /// </para>
        /// </summary>
        private void PostSetCsdEditorUpdate(bool userAsked)
        {
            Repaint();
            EditorApplication.update += WaitOneFrameToUpdatePresets;

            // Do not scan during play mode: the live CsoundUnity instance is already
            // compiling the same CSD and two simultaneous Csound compilations compete
            // for CPU / file I/O, causing the editor to hang.
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // A save in another window is not a request to run the orchestra here. See
            // ScanOnExternalSave for why that matters.
            if (!userAsked && !ScanOnExternalSave.Value) return;

            // Replace the static regex-based parser with a real Csound scan:
            // spin up a temporary Csound instance on a background thread, compile the
            // CSD, run one ksmps, and retrieve the actual channel list.
            // The expanded text, not csoundString: the scan compiles this string on a worker
            // thread with no notion of the csd folder, so an unexpanded #include cannot resolve
            // and the channel list comes back incomplete.
            var csdString = csoundUnity.BuildEffectiveCsdString();
            if (!string.IsNullOrEmpty(csdString))
            {
                CsoundWorker.ScanCsdForChannels(csdString, channels =>
                {
                    // *** BACKGROUND THREAD — do NOT touch EditorApplication or any Unity API ***
                    // Modifying EditorApplication.update from a non-main thread is NOT thread-safe
                    // and causes the editor freeze bug we fixed here.  Only write to the volatile
                    // fields; CheckForPendingScan() polls them on the main thread every editor frame.
                    var audioOuts = new List<string>();
                    foreach (var kv in channels)
                    {
                        if (kv.Value.Type      == CsoundUnityBridge.ChannelType.Audio &&
                            kv.Value.Direction.HasFlag(CsoundUnityBridge.ChannelDirection.Output))
                        {
                            audioOuts.Add(kv.Key);
                        }
                    }
                    // Write the full dict FIRST so that when _pendingAudioChannels becomes
                    // non-null (the signal CheckForPendingScan reads), _pendingAllChannels
                    // is already visible (both fields are volatile).
                    _pendingAllChannels   = channels;
                    _pendingAudioChannels = audioOuts;
                }, csoundUnity.environmentSettings);
            }
        }

        /// <summary>
        /// Called when <see cref="CsoundFileWatcher"/> detects that the CSD file assigned
        /// to a <see cref="CsoundUnity"/> instance has changed on disk.
        /// The watcher has already called <c>csound.SetCsd()</c> (runtime update); this
        /// handler runs the editor-only follow-up: repaint, deferred preset refresh, and
        /// the background Csound channel scan.
        /// </summary>
        private void OnWatcherCsdChanged(CsoundUnity changed)
        {
            if (changed != csoundUnity) return;
            EditorUtility.SetDirty(csoundUnity.gameObject);
            PostSetCsdEditorUpdate(userAsked: false);
        }

        /// <summary>
        /// Registered with <c>EditorApplication.update</c> in <see cref="OnEnable"/> (and removed in
        /// <see cref="OnDisable"/>).  Polls the volatile <see cref="_pendingAudioChannels"/> field and
        /// calls <see cref="ApplyPendingChannelScan"/> as soon as a scan result is available.
        /// <para>
        /// This is the ONLY correct way to react to a background-thread result: the background callback
        /// itself must never touch <c>EditorApplication.update</c> because that event is not thread-safe.
        /// </para>
        /// </summary>
        private void CheckForPendingScan()
        {
            if (_pendingAudioChannels == null) return; // fast path — nothing ready yet
            ApplyPendingChannelScan();
        }

        /// <summary>
        /// Called on the main thread once the background
        /// <see cref="CsoundWorker.ScanCsdForChannels"/> has finished.
        /// Overwrites <c>_availableAudioChannels</c> with the results of the real Csound scan.
        /// </summary>
        private void ApplyPendingChannelScan()
        {
            // Do NOT unregister from EditorApplication.update here — CheckForPendingScan
            // manages the lifetime of the polling; this method just processes one result.

            var audioChannels = _pendingAudioChannels;
            var allChannels   = _pendingAllChannels;
            _pendingAudioChannels = null;
            _pendingAllChannels   = null;
            if (audioChannels == null) return;

            // The scan runs a single ksmps, and chnset creates its channel only when the instrument
            // runs — so a csd that starts later scans empty. More ksmps would not help either: an
            // instrument waiting on MIDI never runs during a scan.
            var declared = CsoundUnity.ParseCsdStringForAudioChannels(csoundUnity.csoundString);

            // Text first: it is the csd's own order, and it does not change between two scans.
            var merged = new List<string>(declared ?? new List<string>());
            foreach (var name in audioChannels)
                if (!merged.Contains(name)) merged.Add(name);

            // Apply before Update: this runs from EditorApplication.update, so it can land while the
            // user is typing in the csd text area, and Update alone would discard that edit.
            serializedObject.ApplyModifiedProperties();
            serializedObject.Update();
            m_availableAudioChannels.ClearArray();
            for (int i = 0; i < merged.Count; i++)
            {
                m_availableAudioChannels.InsertArrayElementAtIndex(i);
                m_availableAudioChannels.GetArrayElementAtIndex(i).stringValue = merged[i];
            }
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(csoundUnity.gameObject);
            Repaint();

            Debug.Log($"[CsoundUnityEditor] Available audio channels: [{string.Join(", ", merged)}] " +
                      $"({audioChannels.Count} from the Csound scan, {merged.Count - audioChannels.Count} " +
                      $"more declared with chnset in the csd)");

            // The scan only sees channels allocated during the first control block.
            if (allChannels == null) return;
            var parsedChannels = csoundUnity.channels;
            if (parsedChannels == null || parsedChannels.Count == 0) return;

            var missingInCsound  = new List<string>(); // parsed by Cabbage but not seen by Csound
            var missingInCabbage = new List<string>(); // seen by Csound (Control) but not in Cabbage

            var cabbageNames = new HashSet<string>();
            foreach (var ch in parsedChannels)
            {
                if (string.IsNullOrWhiteSpace(ch.channel)) continue;
                cabbageNames.Add(ch.channel);
                // hrange / vrange / xypad store a second channel in channelY — include it too
                // so the cross-check doesn't falsely flag it as "not in Cabbage".
                if (!string.IsNullOrWhiteSpace(ch.channelY))
                    cabbageNames.Add(ch.channelY);

                if (ch.type == "label") continue;

                if (!allChannels.ContainsKey(ch.channel))
                    missingInCsound.Add(ch.channel);
                if (!string.IsNullOrWhiteSpace(ch.channelY) && !allChannels.ContainsKey(ch.channelY))
                    missingInCsound.Add(ch.channelY);
            }

            foreach (var kv in allChannels)
            {
                if (kv.Value.Type == CsoundUnityBridge.ChannelType.Control &&
                    !cabbageNames.Contains(kv.Key))
                    missingInCabbage.Add(kv.Key);
            }

            if (missingInCsound.Count > 0)
                Debug.Log($"[CsoundUnityEditor] Channel cross-check — Cabbage channels not seen in the first " +
                          $"control block (they may be allocated by later notes): [{string.Join(", ", missingInCsound)}]");

            if (missingInCabbage.Count > 0)
                Debug.Log($"[CsoundUnityEditor] Channel cross-check — allocated by Csound but NOT in Cabbage " +
                          $"(internal / non-widget channels): [{string.Join(", ", missingInCabbage)}]");

            if (missingInCsound.Count == 0 && missingInCabbage.Count == 0)
                Debug.Log("[CsoundUnityEditor] Channel cross-check — all Cabbage channels match Csound ✓");
        }

        // Two editor frames must pass before the serialized object reflects the updated data
        // after SetCsd() or RefreshPresets() — so this callback defers the final update by one cycle.
        private void WaitOneFrameToUpdatePresets()
        {
            EditorApplication.update -= WaitOneFrameToUpdatePresets;
            EditorApplication.update += UpdatePresets;
        }

        private void UpdatePresets()
        {
            EditorApplication.update -= UpdatePresets;
            if (target == null || serializedObject == null) return;
            serializedObject.Update();
            UpdateAssignablePresets();
            m_currentPreset.objectReferenceValue = null;
            m_currentPresetName.stringValue = "";
            serializedObject.ApplyModifiedProperties();
        }

        private void UpdateAssignablePresets()
        {
            var assetsFolderPath = ExtractAssetsFolderFromPath(m_currentPresetLoadFolder);

            _jsonPresetsPaths = new string[] { };
            _csoundUnityPresetAssetsGUIDs = new string[] { };
            _assignablePresets = new List<CsoundUnityPreset>();

            string[] allJsonPaths;

            if (string.IsNullOrWhiteSpace(m_currentPresetLoadFolder.stringValue))
            {
                _csoundUnityPresetAssetsGUIDs = AssetDatabase.FindAssets("t:CsoundUnityPreset");
                // Query Unity's in-memory asset index instead of scanning every directory under Assets/
                // with Directory.GetFiles(..., AllDirectories).
                var textGuids = AssetDatabase.FindAssets("t:TextAsset", new[] { "Assets" });
                var jsonList  = new List<string>();
                for (int i = 0; i < textGuids.Length; i++)
                {
                    var assetPath = AssetDatabase.GUIDToAssetPath(textGuids[i]);
                    if (!assetPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                    jsonList.Add(Path.GetFullPath(assetPath));
                }
                allJsonPaths = jsonList.ToArray();
            }
            else
            {
                if (!Directory.Exists(m_currentPresetLoadFolder.stringValue))
                {
                    Debug.LogWarning($"Load folder not found, defaulting to {Application.dataPath}");
                    m_currentPresetLoadFolder.stringValue = Application.dataPath;
                }

                if (m_currentPresetLoadFolder.stringValue.Contains("Assets"))
                    _csoundUnityPresetAssetsGUIDs = AssetDatabase.FindAssets("t:CsoundUnityPreset", new string[] { assetsFolderPath });

                allJsonPaths = Directory.GetFiles(m_currentPresetLoadFolder.stringValue, "*.json");
            }

            var filteredJson = new List<string>();
            foreach (var path in allJsonPaths)
            {
                try
                {
                    // A global preset holds a serialized component, not a CsoundUnityPreset, so
                    // it has no csd field to read and nothing to filter it by.
                    if (IsGlobalPreset(path)) { filteredJson.Add(path); continue; }

                    var header = JsonUtility.FromJson<JsonPresetHeader>(File.ReadAllText(path));
                    if (!PresetIsRefused(header.csoundFileName))
                        filteredJson.Add(path);
                }
                catch { /* not a valid CsoundUnityPreset JSON — skip */ }
            }
            _jsonPresetsPaths = filteredJson.ToArray();

            foreach (var guid in _csoundUnityPresetAssetsGUIDs)
            {
                var asset = AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), typeof(CsoundUnityPreset)) as CsoundUnityPreset;
                if (asset == null || PresetIsRefused(asset.csoundFileName)) continue;
                _assignablePresets.Add(asset);
            }

            _presetsInitialized = true;
        }

        [Serializable]
        private struct JsonPresetHeader
        {
            public string csoundFileName;
        }

        private string ExtractAssetsFolderFromPath(SerializedProperty pathProperty)
        {
            var path = pathProperty.stringValue;
            if (!Directory.Exists(path))
            {
                //Debug.Log($"Directory {path} doesn't exist, defaulting to {Application.dataPath}");
                path = pathProperty.stringValue = Application.dataPath;
            }

            var assetsIndex = path.IndexOf("Assets");
            var relativeToAssetsPath = assetsIndex >= 0 ? path.Substring(assetsIndex, path.Length - assetsIndex) : path;
            relativeToAssetsPath = relativeToAssetsPath.Length >= "Assets".Length ? relativeToAssetsPath : path;
            return relativeToAssetsPath;
        }
    private List<string> ScanWebGLAssets()
    {
        var webGLAssetsList = new List<string>();
        var settings = csoundUnity.environmentSettings;
        foreach (var setting in settings)
        {
            if (setting.baseFolder != EnvironmentPathOrigin.StreamingAssets ||
                setting.platform != SupportedPlatform.WebGL) continue;
            var path = Path.Combine(Application.streamingAssetsPath, setting.suffix);
            if (!Directory.Exists(path)) continue;
            var files = Directory.GetFiles(path);
            foreach (var file in files)
            {
                var ext = Path.GetExtension(file);
                if (ext == ".meta") continue; // meta files are Unity-internal, not needed at runtime
                var prefix = $"./StreamingAssets/{setting.suffix}";
                var fileName = Path.GetFileName(file);
                webGLAssetsList.Add($"{prefix}/{fileName}");
            }
        }
        return webGLAssetsList;
    }

        private static MethodInfo GetPowerSliderMethod()
        {
            if (_powerSliderMethod == null)
                _powerSliderMethod = typeof(EditorGUI).GetMethod(
                    "PowerSlider",
                    BindingFlags.NonPublic | BindingFlags.Static,
                    null,
                    new[] { typeof(Rect), typeof(GUIContent), typeof(float), typeof(float), typeof(float), typeof(float) },
                    null
                );
            return _powerSliderMethod;
        }

        /// <summary>
        /// Says that an audio path is clamping this instance's output, while it is happening. At the
        /// top of the inspector on purpose: the distortion of a clamp sounds like a loud mix, so
        /// without this the only notice is a console line that may be cleared or filtered away.
        /// <para>
        /// The regular play-mode refresh also animates this notice.
        /// </para>
        /// </summary>
        private void DrawLoudClampNotice()
        {
            if (!Application.isPlaying || csoundUnity == null) return;
            if (Time.unscaledTime - csoundUnity.LastLoudTime > 1.5f) return;

            // Pulsed, because the inspector repaints continuously in play mode: a band that moves
            // catches the eye where a static one is just another coloured line.
            var pulse = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f));
            var red   = new Color(0.85f * pulse, 0.12f * pulse, 0.10f * pulse);

            DrawAlertBand(red);

            var peak = csoundUnity.LastLoudPeak;
            EditorGUILayout.HelpBox(
                float.IsInfinity(peak) || float.IsNaN(peak)
                    ? "The orchestra is producing samples that are not numbers, and they come out as " +
                      "silence. An opcode given a value outside its range is the usual cause."
                    : $"Clamping: the output reached {peak:F2} and is held at the Loud Volume Warning " +
                      $"threshold of {csoundUnity.loudWarningThreshold}, which is what the distortion " +
                      "is. Turn the orchestra down, or set the threshold where you want the ceiling.",
                MessageType.Warning);

            DrawAlertBand(red);
        }

        /// <summary>A full-width band, for the notice above to be seen and not read past.</summary>
        private static void DrawAlertBand(Color color)
        {
            var rect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none,
                GUILayout.Height(5), GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, color);
        }

        private void DrawDspLoad()
        {
            if (m_measureDspLoad == null) return;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(m_measureDspLoad,
                    new GUIContent("Measure DSP Load",
                        "Enables per-instance DSP load measurement.\n" +
                        "Shows what fraction of the DSP time budget this instance consumes.\n" +
                        "Useful for comparing OnAudioFilterRead vs IAudioGenerator paths.\n" +
                        "Disable in production — uses a Stopwatch on the audio thread."));

                if (Application.isPlaying && csoundUnity != null && m_measureDspLoad.boolValue)
                {
                    if (GUILayout.Button("⬡ Graph", GUILayout.Width(58), GUILayout.Height(18)))
                        AudioRouteGraphWindow.Open();
                }
            }

            if (!Application.isPlaying || csoundUnity == null || !m_measureDspLoad.boolValue) return;

            var load  = csoundUnity.DspLoad;
            var color = load < 0.5f ? new Color(0.2f, 0.8f, 0.3f) :
                          load < 0.8f ? new Color(0.9f, 0.7f, 0.1f) :
                                        new Color(0.9f, 0.2f, 0.1f);

            var barRect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none,
                GUILayout.Height(14), GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(barRect, new Color(0.15f, 0.15f, 0.15f));
            var fill = new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(load), barRect.height);
            EditorGUI.DrawRect(fill, color);
            EditorGUI.LabelField(barRect,
                $"  DSP {load * 100f:F1}%",
                new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Color.white } });
        }

        private void DrawAudioMonitor()
        {
            if (!_audioMonitor.DrawControls(m_updateOutputBuffer, false)) return;
            var block = csoundUnity.OutputBlock;
            _audioMonitor.Draw(block.Samples, block.Channels, csoundUnity.OutputPublisher);
        }

        public override bool RequiresConstantRepaint()
        {
            if (target == null || !Application.isPlaying) return false;
            var now = EditorApplication.timeSinceStartup;
            var interval = (csoundUnity != null && csoundUnity.updateOutputBuffer && _audioMonitor.RequiresConstantRepaint)
                ? (1.0 / 30.0)
                : 0.1;
            if (now < _nextLiveRepaint) return false;
            _nextLiveRepaint = now + interval;
            return true;
        }

        #endregion

        #region Private helpers
        /// <summary>
        /// The style for the number drawn inside a meter bar, built once. A meter row is redrawn every
        /// frame in play mode, and a GUIStyle allocated per repaint is what turns that into a stall.
        /// </summary>
        private static GUIStyle _meterNumberStyle;
        private static GUIStyle MeterNumberStyle =>
            _meterNumberStyle ??= new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleRight,
                normal    = { textColor = new Color(0.85f, 0.85f, 0.85f) }
            };


        /// <summary>
        /// Recomputes kr = sr / ksmps and writes it back to <paramref name="krProp"/>.
        /// Uses <paramref name="ksmps"/> as the source of truth so that changing
        /// the audio device (sr change) keeps ksmps constant instead of drifting.
        /// Only writes when the value actually changes to avoid spurious scene dirtying.
        /// </summary>
        private static void SnapKrToSr(int sr, SerializedProperty krProp, SerializedProperty ksmpsProp = null)
        {
            if (sr <= 0) return;
            var kr = krProp.intValue;
            if (kr <= 0 || kr > sr)
            {
                krProp.intValue = sr;
                if (ksmpsProp != null) ksmpsProp.intValue = 1;
                return;
            }

            int ksmps;
            if (ksmpsProp != null && ksmpsProp.intValue > 0)
            {
                // Use stored ksmps so sr changes keep ksmps stable.
                ksmps = ksmpsProp.intValue;
            }
            else
            {
                // Fallback: round from current kr (first-time migration).
                ksmps = Mathf.Max(1, Mathf.RoundToInt(sr / (float)kr));
                if (ksmpsProp != null) ksmpsProp.intValue = ksmps;
            }

            var snapped = Mathf.Max(1, sr / ksmps);
            if (krProp.intValue != snapped)
                krProp.intValue = snapped;
        }

        #endregion

        #region UI Layout

        private void DrawUILayout()
        {
            _drawUILayout = EditorGUILayout.Foldout(_drawUILayout,
                new GUIContent("UI Layout",
                    "Builds a Canvas of UI components from the bounds() of the Cabbage widgets, " +
                    "as an approximation of the original layout."), true);
            if (!_drawUILayout) return;

            EditorGUI.indentLevel++;

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            _uiSettings = (CsoundUnityUISettings)EditorGUILayout.ObjectField(
                new GUIContent("Settings Asset",
                    "Which prefab is used for each Cabbage widget type, and the font scale. " +
                    "Shared by every instance that points at it."),
                _uiSettings, typeof(CsoundUnityUISettings), false);
            if (EditorGUI.EndChangeCheck())
            {
                if (_uiSettings != null)
                    SessionState.SetString(UISettingsSessionKey, AssetDatabase.GetAssetPath(_uiSettings));
                else
                    SessionState.EraseString(UISettingsSessionKey);
            }

            if (!_uiSettings && GUILayout.Button("Create", GUILayout.Width(60)))
            {
                _uiSettings = CreateInstance<CsoundUnityUISettings>();
                AutoPopulateSettings(_uiSettings);
                var assetPath = AssetDatabase.GenerateUniqueAssetPath(UISettingsDefaultPath);
                AssetDatabase.CreateAsset(_uiSettings, assetPath);
                AssetDatabase.SaveAssets();
                SessionState.SetString(UISettingsSessionKey, assetPath);
            }
            EditorGUILayout.EndHorizontal();

            if (!_uiSettings)
            {
                EditorGUILayout.HelpBox(
                    "Create or assign a UI Layout Settings asset to configure prefab mappings.",
                    MessageType.Info);
                EditorGUI.indentLevel--;
                return;
            }

            if (GUILayout.Button("Auto-populate prefabs from package"))
                AutoPopulateSettings(_uiSettings);

            EditorGUILayout.Space(4);

            if (_uiSettingsSerializedObject == null || _uiSettingsSerializedObject.targetObject != _uiSettings)
                _uiSettingsSerializedObject = new SerializedObject(_uiSettings);
            var so = _uiSettingsSerializedObject;
            so.Update();
            var mapProp = so.FindProperty("typePrefabMap");

            // Ensure the list has an entry for every supported type
            foreach (var t in CsoundUnityUISettings.SupportedTypes)
            {
                var found = false;
                for (var i = 0; i < mapProp.arraySize; i++)
                {
                    if (mapProp.GetArrayElementAtIndex(i)
                            .FindPropertyRelative("type").stringValue != t) continue;
                    found = true; break;
                }

                if (found) continue;
                mapProp.arraySize++;
                var elem = mapProp.GetArrayElementAtIndex(mapProp.arraySize - 1);
                elem.FindPropertyRelative("type").stringValue    = t;
                elem.FindPropertyRelative("prefab").objectReferenceValue = null;
            }

            for (var i = 0; i < mapProp.arraySize; i++)
            {
                var elem   = mapProp.GetArrayElementAtIndex(i);
                var label  = elem.FindPropertyRelative("type").stringValue;
                var prefab = elem.FindPropertyRelative("prefab");
                prefab.objectReferenceValue = EditorGUILayout.ObjectField(
                    label, prefab.objectReferenceValue, typeof(GameObject), false);
            }

            EditorGUILayout.Space(4);
            var fontScaleProp = so.FindProperty("fontScale");
            fontScaleProp.floatValue = EditorGUILayout.FloatField(
                new GUIContent("Font Scale",
                    "Multiplier applied to the font size of all Text components in the generated UI."),
                fontScaleProp.floatValue);

            if (so.ApplyModifiedProperties())
                EditorUtility.SetDirty(_uiSettings);

            EditorGUILayout.Space(6);
            var hasCsd  = m_channelControllers != null && m_channelControllers.arraySize > 0;
            EditorGUI.BeginDisabledGroup(!hasCsd);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(new GUIContent("Create UI",
                    "Builds the panel from scratch, replacing one that is already there."),
                    GUILayout.Width(100)))
                CreateUI(replace: true);
            if (GUILayout.Button(new GUIContent("Update UI",
                    "Keeps the panel and brings it up to date with the csd: resizes it, moves the " +
                    "widgets back to their bounds, and adds the ones the csd gained. A widget whose " +
                    "prefab changed in the map is not swapped, which needs Create UI."),
                    GUILayout.Width(100)))
                CreateUI(replace: false);
            using (new EditorGUI.DisabledScope(FindGeneratedPanel() == null))
            {
                if (GUILayout.Button(new GUIContent("Clear UI",
                        "Deletes the generated panel. The Canvas is left alone: it may hold UI of " +
                        "your own. Undo brings it back."),
                        GUILayout.Width(100)))
                    ClearUI();
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            EditorGUI.EndDisabledGroup();

            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Scans the package Prefabs folder and fills <paramref name="settings"/> with
        /// any prefab whose name matches a supported type.
        /// </summary>
        private void AutoPopulateSettings(CsoundUnityUISettings settings)
        {
            // type → expected prefab name
            var nameMap = new Dictionary<string, string>
            {
                { "hslider",  "CsoundUnity_HSlider"      },
                { "vslider",  "CsoundUnity_VSlider"       },
                { "rslider",  "CsoundUnity_Knob"          },
                { "encoder",  "CsoundUnity_Encoder"       },
                { "hrange",   "CsoundUnity_HRangeSlider"  },
                { "vrange",   "CsoundUnity_VRangeSlider"  },
                { "button",   "CsoundUnity_Button"        },
                { "checkbox", "CsoundUnity_Toggle"        },
                { "combobox", "CsoundUnity_Dropdown"      },
                { "xypad",    "CsoundUnity_XYPad"         },
                { "nslider",  "CsoundUnity_NSlider"       },
                { "label",    "CsoundUnity_Label"         },
                { "vmeter",   "CsoundUnity_VMeter"        },
                { "hmeter",   "CsoundUnity_HMeter"        },
            };

            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsFolder });
            var prefabLookup = new Dictionary<string, GameObject>();
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var go   = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go) prefabLookup[go.name] = go;
            }

            // Ensure list contains an entry for every supported type, then fill prefab refs
            foreach (var t in CsoundUnityUISettings.SupportedTypes)
            {
                var entry = settings.typePrefabMap.Find(e => e.type == t);
                if (entry == null)
                {
                    entry = new CsoundUnityUISettings.TypePrefabEntry { type = t };
                    settings.typePrefabMap.Add(entry);
                }

                if (nameMap.TryGetValue(t, out var prefabName) &&
                    prefabLookup.TryGetValue(prefabName, out var prefab))
                    entry.prefab = prefab;
            }

            // SetDirty alone leaves the change in memory until Unity decides to write: pressing the
            // button and seeing nothing happen on disk is a good way to doubt it worked.
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The generated panel under this instance, or <c>null</c> when there is none.
        /// </summary>
        private GameObject FindGeneratedPanel()
        {
            if (!csoundUnity) return null;
            foreach (var canvas in csoundUnity.GetComponentsInChildren<Canvas>(true))
            {
                var panel = canvas.transform.Find(GeneratedPanelName);
                if (panel) return panel.gameObject;
            }
            return null;
        }

        /// <summary>
        /// Deletes the generated panel, and nothing else. The Canvas stays: Create UI makes one
        /// only when the instance has none, so it may well be the scene's own.
        /// </summary>
        private void ClearUI()
        {
            var panel = FindGeneratedPanel();
            if (panel == null) return;

            var count = panel.transform.childCount;
            Undo.DestroyObjectImmediate(panel);
            Debug.Log($"[CsoundUnity] UI cleared: {count} widget(s) removed.");
        }

        /// <summary>
        /// Generates (or updates) the Unity Canvas UI from the CSD's Cabbage widget data.
        /// </summary>
        /// <param name="replace">If true, destroys any existing UI Panel before regenerating.</param>
        private void CreateUI(bool replace)
        {
            if (!csoundUnity || !_uiSettings) return;

            var channels = csoundUnity.channels;
            if (channels == null || channels.Count == 0) return;

            var form = channels.Find(c => c.type == "form");
            var formW = form != null && form.width  > 0 ? form.width  : 400;
            var formH = form != null && form.height > 0 ? form.height : 300;

            var canvas = csoundUnity.GetComponentInChildren<Canvas>();
            if (!canvas)
            {
                var canvasGO = new GameObject("Canvas");
                canvasGO.transform.SetParent(csoundUnity.transform, false);
                canvas = canvasGO.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasGO.AddComponent<UnityEngine.UI.CanvasScaler>();
                canvasGO.AddComponent<UnityEngine.UI.GraphicRaycaster>();
                Undo.RegisterCreatedObjectUndo(canvasGO, "Create CsoundUnity UI Canvas");
            }

            CsoundUnityUIMenu.EnsureEventSystem();

            // Find or replace the Panel
            const string panelName = GeneratedPanelName;
            var existingPanel = canvas.transform.Find(panelName);
            if (existingPanel)
            {
                if (replace)
                    Undo.DestroyObjectImmediate(existingPanel.gameObject);
                else
                {
                    // Reposition existing widgets and reapply font scale
                    UpdateUIPositions(existingPanel.gameObject, channels, csoundUnity, _uiSettings.fontScale);
                    return;
                }
            }

            var panelGO = new GameObject(panelName);
            panelGO.transform.SetParent(canvas.transform, false);
            Undo.RegisterCreatedObjectUndo(panelGO, "Create CsoundUnity UI Panel");

            var panelRect = panelGO.AddComponent<RectTransform>();
            // Anchor to top-left of canvas, pivot top-left
            panelRect.anchorMin  = new Vector2(0f, 1f);
            panelRect.anchorMax  = new Vector2(0f, 1f);
            panelRect.pivot      = new Vector2(0f, 1f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta  = new Vector2(formW, formH);

            // Optional background image
            var bg = panelGO.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.15f, 0.15f, 0.15f, 1f);

            // Instantiate a widget for each channel that has valid bounds
            foreach (var ch in channels)
            {
                if (ch.type == "form" || string.IsNullOrEmpty(ch.channel)) continue;
                if (ch.width <= 0 && ch.height <= 0) continue;

                SpawnWidget(panelGO.transform, ch, csoundUnity, _uiSettings);
            }

            Selection.activeGameObject = panelGO;
            Debug.Log($"[CsoundUnity] UI generated: {panelGO.transform.childCount} widgets in '{panelName}' ({formW}×{formH} px).");
        }

        private void UpdateUIPositions(GameObject panel, List<CsoundChannelController> channels,
            CsoundUnity csound, float fontScale)
        {
            // The panel first: the form's size is a channel like any other, and a csd whose form
            // grew leaves the widgets on its right outside a panel that never resized. Update UI
            // says it updates the UI, so it has to include the thing holding it.
            var form  = channels.Find(c => c.type == "form");
            var panelRect = panel.GetComponent<RectTransform>();
            if (form != null && panelRect != null && form.width > 0 && form.height > 0)
                panelRect.sizeDelta = new Vector2(form.width, form.height);

            var added = 0;

            foreach (var ch in channels)
            {
                if (ch.type == "form" || string.IsNullOrEmpty(ch.channel)) continue;
                if (ch.width <= 0 && ch.height <= 0) continue;

                // By the generated name, falling back to the bare channel so a panel built before
                // the names carried the type is still recognised instead of being duplicated.
                var child = panel.transform.Find(WidgetName(ch)) ?? panel.transform.Find(ch.channel);
                if (child)
                {
                    PositionWidget(child.gameObject, ch);
                    LinkWidget(child.gameObject, ch, csound, fontScale);
                }
                else if (_uiSettings != null)
                {
                    // A channel the csd gained since the panel was built. Skipping it was the
                    // reason Update UI quietly ignored new widgets.
                    added += SpawnWidget(panel.transform, ch, csound, _uiSettings) != null ? 1 : 0;
                }
            }

            if (added > 0)
                Debug.Log($"[CsoundUnity] Update UI added {added} widget(s) the csd gained.");
            Debug.Log("[CsoundUnity] UI positions updated.");
        }

        /// <summary>
        /// What a generated widget is called in the Hierarchy: the channel, then the kind of
        /// widget it is. The channel alone left a list of names that said nothing about what each
        /// one was, and a row of `cutoff`, `pitch`, `modX` is no help when you are looking for the
        /// knob.
        /// </summary>
        private static string WidgetName(CsoundChannelController ch)
        {
            // Cabbage's own names, with the one exception everybody calls something else.
            var kind = ch.type == "rslider" ? "knob" : ch.type;
            if (string.IsNullOrEmpty(kind)) kind = "widget";

            if (string.IsNullOrWhiteSpace(ch.channel)) return kind;

            // The caption first, because it is what the widget says on screen. The channel comes
            // after it, because that is what you search for when a script does not find it. When
            // the two are the same word there is no point printing it twice.
            var caption = ch.text;
            var same = string.IsNullOrWhiteSpace(caption) ||
                       string.Equals(caption, ch.channel, StringComparison.OrdinalIgnoreCase);

            return same ? $"{ch.channel} - {kind}" : $"{caption} ({ch.channel}) - {kind}";
        }

        /// <summary>
        /// Instantiates the prefab for one channel, names it, places it and wires it. Shared by
        /// Create UI and Update UI, so a widget added to the csd after the panel was built is not
        /// a reason to throw the panel away and start again.
        /// </summary>
        /// <returns>The new GameObject, or <c>null</c> when no prefab is mapped for that type.</returns>
        private static GameObject SpawnWidget(Transform parent, CsoundChannelController ch,
            CsoundUnity csound, CsoundUnityUISettings settings)
        {
            var prefab = settings.GetPrefab(ch.type);
            if (!prefab)
            {
                // A settings asset made before this widget type existed has no entry for it, and a
                // widget with no prefab is one the panel comes out without.
                Debug.LogWarning($"CsoundUnity UI: no prefab for '{ch.type}', so the widget " +
                                 $"'{ch.channel}' was skipped. Press Auto-populate prefabs from " +
                                 "package in the UI Layout foldout, then build the UI again.");
                return null;
            }

            var widgetGO = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Undo.RegisterCreatedObjectUndo(widgetGO, "Create CsoundUnity Widget");
            widgetGO.name = WidgetName(ch);

            PositionWidget(widgetGO, ch);
            LinkWidget(widgetGO, ch, csound, settings.fontScale);
            return widgetGO;
        }

        /// <summary>
        /// Sets the RectTransform of <paramref name="widgetGO"/> from the Cabbage bounds.
        /// Cabbage origin is top-left with Y going down; Unity Canvas (anchor top-left) uses (x, -y).
        /// </summary>
        private static void PositionWidget(GameObject widgetGO, CsoundChannelController ch)
        {
            var rt = widgetGO.GetComponent<RectTransform>();
            if (!rt) return;
            rt.anchorMin        = new Vector2(0f, 1f);
            rt.anchorMax        = new Vector2(0f, 1f);
            rt.pivot            = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(ch.x, -ch.y);
            rt.sizeDelta        = new Vector2(ch.width, ch.height);
        }

        /// <summary>
        /// Wires the <see cref="CsoundUnity"/> reference and channel name on the widget,
        /// and applies the font scale to any <see cref="UnityEngine.UI.Text"/> components.
        /// </summary>
        private static void LinkWidget(
            GameObject widgetGO,
            CsoundChannelController ch,
            CsoundUnity csound,
            float fontScale)
        {
            // Set _csound and _channel via reflection so we don't need hard casts to each type.
            // Iterate all MonoBehaviours on the root to find the one that owns _channel.
            foreach (var mono in widgetGO.GetComponents<MonoBehaviour>())
            {
                if (mono == null) continue;
                var so     = new SerializedObject(mono);
                var chProp = so.FindProperty("_channel");
                if (chProp == null) continue;          // not a Csound widget component

                var csProp = so.FindProperty("_csound");
                if (csProp != null) csProp.objectReferenceValue = csound;
                chProp.stringValue = ch.channel;

                // A Cabbage button or checkbox carries a channel, not a score, so the component
                // has to be in Channel mode. Left on its Score default it shows "No score set" and
                // does nothing, which is what every generated button used to do. The checkbox is
                // covered too: it maps to the Toggle, but anyone who points it back at the Button
                // prefab should still get a control that works.
                if (ch.type == "button" || ch.type == "checkbox")
                {
                    var modeProp = so.FindProperty("_mode");
                    if (modeProp != null && modeProp.propertyType == SerializedPropertyType.Enum)
                        modeProp.enumValueIndex = (int)CsoundUnityButton.ButtonMode.Channel;
                }

                so.ApplyModifiedProperties();
                break;
            }

            FillWidgetText(widgetGO, ch);

            // Apply font scale
            if (Mathf.Approximately(fontScale, 1f)) return;
            foreach (var txt in widgetGO.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                txt.fontSize = Mathf.Max(1, Mathf.RoundToInt(txt.fontSize * fontScale));
        }

        /// <summary>
        /// Writes the caption and the starting value into the widget's Text fields.
        /// <para>
        /// The components do this themselves in <c>Init</c>, which runs in play mode. Without it
        /// here, a panel fresh out of Create UI reads "Channel" and "Value" on every widget: the
        /// prefabs' placeholders. A layout you cannot read until you press Play is half a layout.
        /// </para>
        /// </summary>
        private static void FillWidgetText(GameObject widgetGO, CsoundChannelController ch)
        {
            var caption = string.IsNullOrWhiteSpace(ch.text) ? ch.channel : ch.text;

            foreach (var mono in widgetGO.GetComponents<MonoBehaviour>())
            {
                if (mono == null) continue;
                var so = new SerializedObject(mono);
                if (so.FindProperty("_channel") == null) continue;   // not a Csound widget

                SetText(so, "_labelText",        caption);
                SetText(so, "_channelLabelText", caption);
                SetText(so, "_labelX",           caption);
                SetText(so, "_labelY",           caption);

                // A combobox shows its option, everything else its number.
                var value = ch.IsCombobox && ch.options != null && ch.options.Length > 0
                    ? ch.options[Mathf.Clamp((int)ch.value - 1, 0, ch.options.Length - 1)]
                    : ch.value.ToString("0.##");
                SetText(so, "_valueText", value);
                break;
            }

            FillDropdownOptions(widgetGO, ch);
        }

        /// <summary>
        /// Puts the combobox's own options into the Dropdown, and selects the one the csd starts
        /// on. Without this the generated panel offers "Option A, Option B, Option C", which is
        /// what the prefab ships with, until play mode fills them in.
        /// </summary>
        private static void FillDropdownOptions(GameObject widgetGO, CsoundChannelController ch)
        {
            if (!ch.IsCombobox || ch.options == null || ch.options.Length == 0) return;

            var dropdown = widgetGO.GetComponent<UnityEngine.UI.Dropdown>();
            if (dropdown == null) return;

            Undo.RecordObject(dropdown, "Set CsoundUnity Dropdown Options");
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(ch.options));

            // Cabbage counts its options from 1, Unity from 0.
            dropdown.SetValueWithoutNotify(
                Mathf.Clamp((int)ch.value - 1, 0, ch.options.Length - 1));
            dropdown.RefreshShownValue();
            EditorUtility.SetDirty(dropdown);
        }

        /// <summary>Writes <paramref name="value"/> into the Text a serialized field points at.</summary>
        private static void SetText(SerializedObject so, string field, string value)
        {
            var prop = so.FindProperty(field);
            var txt  = prop?.objectReferenceValue as UnityEngine.UI.Text;
            if (txt == null) return;

            Undo.RecordObject(txt, "Set CsoundUnity Widget Text");
            txt.text = value;
            EditorUtility.SetDirty(txt);
        }

        #endregion UI Layout
    }

    /// <summary>
    /// Keeps the inspector from drawing a component header for an object that a play mode
    /// transition has already destroyed.
    /// </summary>
    /// <remarks>
    /// Leaving play mode reloads the scene, and entering it reloads the scene and the C# domain
    /// unless the project opts out of either. Both ways the objects are invalidated before the
    /// inspector rebuilds its tracker, and in that repaint window drawing a component titlebar
    /// reads <c>Behaviour.enabled</c> on a destroyed object. Clearing the selection first leaves
    /// the tracker nothing stale to draw, and it comes back once the new objects are live.
    /// Only a selection that holds a <see cref="CsoundUnity"/> or a <see cref="CsoundUnityChild"/>
    /// is touched: those inspectors keep repainting across the transition, and a project that does
    /// not use Csound in the scene it is playing should not see its selection move. The selection
    /// travels as <see cref="GlobalObjectId"/> in <see cref="SessionState"/>, which outlives the
    /// domain reload that a static field does not.
    /// </remarks>
    [InitializeOnLoad]
    internal static class CsoundUnityPlayModeSelectionGuard
    {
        private const string SavedSelectionKey = "CsoundUnity.PlayModeSelectionGuard.Selection";

        static CsoundUnityPlayModeSelectionGuard()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            switch (state)
            {
                case PlayModeStateChange.ExitingEditMode:
                case PlayModeStateChange.ExitingPlayMode:
                    StashSelection();
                    break;

                case PlayModeStateChange.EnteredPlayMode:
                case PlayModeStateChange.EnteredEditMode:
                    RestoreSelection();
                    break;
            }
        }

        private static void StashSelection()
        {
            var selection = Selection.objects;
            if (!HoldsCsoundUnity(selection)) return;
            var ids = new GlobalObjectId[selection.Length];
            GlobalObjectId.GetGlobalObjectIdsSlow(selection, ids);
            var parts = new string[ids.Length];
            for (var i = 0; i < ids.Length; i++)
            {
                parts[i] = ids[i].ToString();
            }
            SessionState.SetString(SavedSelectionKey, string.Join("\n", parts));
            Selection.objects = System.Array.Empty<UnityEngine.Object>();
            ActiveEditorTracker.sharedTracker.ForceRebuild();
        }

        private static void RestoreSelection()
        {
            var saved = SessionState.GetString(SavedSelectionKey, string.Empty);
            if (string.IsNullOrEmpty(saved)) return;
            SessionState.EraseString(SavedSelectionKey);
            var parts = saved.Split('\n');
            var ids = new List<GlobalObjectId>(parts.Length);
            foreach (var part in parts)
            {
                if (GlobalObjectId.TryParse(part, out var id)) ids.Add(id);
            }
            if (ids.Count == 0) return;
            var resolved = new UnityEngine.Object[ids.Count];
            GlobalObjectId.GlobalObjectIdentifiersToObjectsSlow(ids.ToArray(), resolved);
            // An object the transition did not bring back, such as one the scene created while
            // playing, would put the header right back on a destroyed target.
            var alive = new List<UnityEngine.Object>(resolved.Length);
            foreach (var o in resolved)
            {
                if (o != null) alive.Add(o);
            }
            if (alive.Count == 0) return;
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            Selection.objects = alive.ToArray();
        }

        private static bool HoldsCsoundUnity(UnityEngine.Object[] selection)
        {
            foreach (var o in selection)
            {
                var go = o as GameObject;
                if (go == null && o is Component component) go = component.gameObject;
                if (go == null) continue;
                if (go.GetComponent<CsoundUnity>() != null) return true;
                if (go.GetComponent<CsoundUnityChild>() != null) return true;
            }
            return false;
        }
    }
}
