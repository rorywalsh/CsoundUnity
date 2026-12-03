using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using Csound.Unity;
using UnityEngine.Audio;
using Native = Csound.Unity.CsoundCSharp.Csound.NativeMethods;

internal static class CallbackBench
{
    private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const int Warmup = 512;
    private const int Measured = 5000;
    private const int Verified = 32;

    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string csd = File.ReadAllText(args[0]);
        var path = (AudioPath)Enum.Parse(typeof(AudioPath), args[1]);
        int frames = int.Parse(args[2]);
        int period = int.Parse(args[3]);
        bool monitor = bool.Parse(args[4]);
        bool namedProbe = bool.Parse(args[5]);
        if (namedProbe)
        {
            const string stereoOutput = "outs a0, a1";
            if (!csd.Contains(stereoOutput)) throw new ArgumentException("Expected MappingTone2.csd.");
            csd = csd.Replace(stereoOutput, "chnset a1, \"right\"\n  " + stereoOutput);
        }

        var handle = Native.csoundCreate(IntPtr.Zero, ".");
        if (handle == IntPtr.Zero) throw new InvalidOperationException("csoundCreate failed.");
        try
        {
            Native.csoundSetHostAudioIO(handle);
            Native.csoundSetOption(handle, "-n");
            Native.csoundSetOption(handle, "--sample-rate=48000");
            Native.csoundSetOption(handle, "--ksmps=" + period);
            if (Native.csoundCompileCSD(handle, csd, 1, 0) != 0 || Native.csoundStart(handle) != 0 ||
                Native.csoundGetKsmps(handle) != period || Native.csoundGetSr(handle) != 48000)
                throw new InvalidOperationException("Unexpected orchestra or host configuration.");
            Native.csoundSetControlChannel(handle, "amp", 0.12);
            Native.csoundSetControlChannel(handle, "freq", 220);
            Measure(handle, path, frames, period, monitor, namedProbe);
        }
        finally
        {
            Native.csoundDestroy(handle);
        }
    }

    private static void Measure(IntPtr handle, AudioPath path, int frames, int period, bool monitor, bool namedProbe)
    {
        // The Mono CLI has no Unity object lifecycle. Install only the state the native host and
        // component normally prepare before the first callback. All rendering uses the package DLL.
        var bridge = (CsoundUnityBridge)FormatterServices.GetUninitializedObject(typeof(CsoundUnityBridge));
        bridge.csound = handle;
        uint channels = Native.csoundGetChannels(handle, 0);
        Set(bridge, "_nchnlsCached", channels);
        Set(bridge, "_ksmpsCache", (uint)period);
        bridge.LoudThreshold = 10f;

        var component = (CsoundUnity)FormatterServices.GetUninitializedObject(typeof(CsoundUnity));
        foreach (var name in new[] { "_availableAudioChannels", "_audioChannelsToAdd", "_audioChannelsToRemove",
            "namedAudioChannelDataDict", "namedAudioChannelTempBufferDict", "_publishedAudioChannels", "_outputBufferPublisher" })
        {
            var field = typeof(CsoundUnity).GetField(name, Instance);
            field.SetValue(component, Activator.CreateInstance(field.FieldType, true));
        }
        Set(component, "csound", bridge);
        Set(component, "_activeAndEnabled", true);
        Set(component, "initialized", true);
        Set(component, "compiledOk", true);
        Set(component, "zerdbfs", 1f);
        Set(component, "bufferSize", frames);
        Set(component, "_ksmpsBlockSizeWarned", true); // The CLI has no Unity console.
        Set(component, "_ksmps", (uint)period);
        Set(component, "_audioPath", path);
        Set(component, "_usingCarrierClip", path == AudioPath.OnAudioFilterRead);
        Set(component, "_carrierChannels", 2);
        component.loudVolumeWarning = true;
        component.loudWarningThreshold = 10f;
        component.updateOutputBuffer = monitor;
        component.audioRate = 48000;
        Bind<Action>(component, "InitSpoutChannels")();
        if (namedProbe) component.AddAudioChannel("right");

        var filter = Bind<Action<float[], int>>(component, "OnAudioFilterRead");
        int id = CsoundBridgeRegistry.Register(bridge);
        RegisterCapture(component, id);
        CsoundBridgeRegistry.RegisterSpinFillCallback(id, Bind<Action<int>>(component, "OnSpinFillCallback"));
        var generator = new CsoundRealtime { InstanceId = id };
        var root = new CsoundRootRealtime { InstanceId = id };
        var samples = new float[frames * 2];
        var snapshot = new float[frames];
        var bytes = new byte[samples.Length * sizeof(float)];
        var ticks = new long[Measured];
        var names = new List<string> { "main_out_0", "main_out_1" };
        if (namedProbe) names.Add("right");
        var cursors = new int[names.Count];
        double energy = 0;
        int tapErrors = 0, monitorErrors = 0, publicationErrors = 0;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (int i = -Warmup; i < Measured; i++)
        {
            Array.Fill(samples, 1f);
            var buffer = new ChannelBuffer(samples, 2);
            long start = Stopwatch.GetTimestamp();
            switch (path)
            {
                case AudioPath.OnAudioFilterRead: filter(samples, 2); break;
                case AudioPath.IAudioGenerator:
                    generator.Process(default, default, buffer, default);
                    filter(samples, 2);
                    break;
                case AudioPath.RootOutput: root.EndProcessing(default, default, buffer); break;
                default: throw new ArgumentOutOfRangeException(nameof(path));
            }
            long elapsed = Stopwatch.GetTimestamp() - start;
            if (i < 0) continue;
            ticks[i] = elapsed;
            if (i >= Verified) continue;

            Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
            hash.AppendData(bytes);
            foreach (float sample in samples) energy += sample * sample;
            for (int tap = 0; tap < names.Count; tap++)
            {
                int channel = Math.Min(1, tap);
                var published = component.GetPublishedAudioChannel(names[tap]);
                if (published == null || published.Read(snapshot, frames, ref cursors[tap]) != frames)
                {
                    publicationErrors++;
                    continue;
                }
                for (int f = 0; f < frames; f++)
                    if (snapshot[f] != samples[2 * f + channel]) tapErrors++;
            }
            if (monitor)
            {
                var output = component.OutputBuffer;
                int width = component.OutputChannels;
                int expectedWidth = path == AudioPath.IAudioGenerator ? 2 : (int)channels;
                if (width != expectedWidth || output.Length != frames * width)
                    throw new InvalidOperationException("Unexpected monitor layout.");
                for (int f = 0; f < frames; f++)
                    for (int ch = 0; ch < 2; ch++)
                        if (output[f * width + ch] != samples[f * 2 + ch]) monitorErrors++;
            }
        }

        CsoundBridgeRegistry.Unregister(id);
        if (!(energy > 0) || double.IsInfinity(energy)) throw new InvalidOperationException("Invalid output energy.");
        Array.Sort(ticks);
        double Micros(int rank) => ticks[rank - 1] * 1000000.0 / Stopwatch.Frequency;
        string digest = BitConverter.ToString(hash.GetHashAndReset()).Replace("-", "");
        Console.WriteLine($"RESULT,{digest},{tapErrors},{monitorErrors},{publicationErrors}," +
            $"{Micros(Measured / 2):F3},{Micros(Measured * 95 / 100):F3},{Micros(Measured * 99 / 100):F3}");
    }

    private static void RegisterCapture(CsoundUnity component, int id)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        var registry = typeof(CsoundBridgeRegistry);
        var registration = registry.GetMethod("RegisterOutputCallback", flags);
        string name = registration == null ? "OnKsmpsCallback" : "CaptureOutputSegment";
        registration ??= registry.GetMethod("RegisterKsmpsCallback", flags);
        var capture = typeof(CsoundUnity).GetMethod(name, Instance)
            .CreateDelegate(registration.GetParameters()[1].ParameterType, component);
        registration.Invoke(null, new object[] { id, capture });
    }

    private static void Set(object target, string name, object value)
        => target.GetType().GetField(name, Instance).SetValue(target, value);

    private static T Bind<T>(CsoundUnity target, string name) where T : Delegate
        => (T)typeof(CsoundUnity).GetMethod(name, Instance).CreateDelegate(typeof(T), target);
}
