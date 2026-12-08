/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"),
to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR
ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH
THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Csound.Unity.Utilities
{
    /// <summary>
    /// Utility class for writing WAV and AIFF audio files from Unity AudioClip data.
    /// </summary>
    public static class WriteAudioFileUtils
    {
        #region Public API

        /// <summary>
        /// Writes an audio file from the provided AudioClip to the specified destination.
        /// The output format is determined by the file extension of <paramref name="destination"/>; WAV and AIFF are supported.
        /// </summary>
        /// <param name="clip">The AudioClip containing the audio data.</param>
        /// <param name="destination">The destination path for the output audio file, including the file extension.</param>
        /// <param name="bitsPerSample">The desired bits per sample of the output audio file (default: 16).</param>
        /// <param name="fallbackToWav">When <c>true</c>, falls back to WAV format if the destination has no extension or an unsupported one. Default is <c>false</c>.</param>
        /// <returns>True if the writing succeeds; false otherwise.</returns>
        public static bool WriteAudioFile(AudioClip clip, string destination, int bitsPerSample = 16, bool fallbackToWav = false)
        {
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);

            var extension = Path.GetExtension(destination);
            if (string.IsNullOrWhiteSpace(extension) && fallbackToWav)
            {
                destination += ".wav";
            }

            switch (extension.ToLower())
            {
                case ".aif":
                case ".aiff":
                    return WriteAif(data, destination, clip.channels, clip.frequency, bitsPerSample);
                case ".wav":
                case ".wave":
                    return WriteWav(data, destination, clip.channels, clip.frequency, bitsPerSample);
                default:
                    if (fallbackToWav)
                    {
                        return WriteWav(data, destination, clip.channels, clip.frequency, bitsPerSample);
                    }
                    Debug.LogError($"Csound.Unity.Utilities.WriteAudioFileUtils: FORMAT NOT SUPPORTED! Cannot Write Audio File {clip} to {destination}, extension: {extension}");
                    break;
            }

            return false;
        }

        /// <summary>
        /// Writes audio data to an AIFF (Audio Interchange File Format) file.
        /// </summary>
        /// <param name="samples">The audio samples to write.</param>
        /// <param name="destination">The destination path for the AIFF file.</param>
        /// <param name="channels">The number of audio channels.</param>
        /// <param name="frequency">The sample rate in Hertz (Hz).</param>
        /// <param name="bitsPerSample">The number of bits per sample (8, 16, 24 or 32).</param>
        /// <returns>True if the writing succeeds; false otherwise.</returns>
        public static bool WriteAif(float[] samples, string destination, int channels, int frequency, int bitsPerSample)
        {
            return WriteAif(samples, samples != null ? samples.Length : 0, destination, channels, frequency, bitsPerSample);
        }

        /// <summary>
        /// Writes the first <paramref name="sampleCount"/> samples of <paramref name="samples"/> to an
        /// AIFF (Audio Interchange File Format) file without allocating a trimmed copy.
        /// </summary>
        /// <param name="samples">Buffer containing interleaved audio samples.</param>
        /// <param name="sampleCount">Number of samples from <paramref name="samples"/> to write.</param>
        /// <param name="destination">The destination path for the AIFF file.</param>
        /// <param name="channels">The number of audio channels.</param>
        /// <param name="frequency">The sample rate in Hertz (Hz).</param>
        /// <param name="bitsPerSample">The number of bits per sample (8, 16, 24 or 32).</param>
        /// <returns>True if the writing succeeds; false otherwise.</returns>
        public static bool WriteAif(float[] samples, int sampleCount, string destination, int channels, int frequency, int bitsPerSample)
        {
            if (samples == null || sampleCount < 0 || sampleCount > samples.Length)
            {
                Debug.LogError("[WriteAudioFileUtils] Invalid samples buffer or sampleCount for AIFF output.");
                return false;
            }
            if (channels <= 0 || frequency <= 0)
            {
                Debug.LogError($"[WriteAudioFileUtils] Invalid AIFF format parameters: channels={channels}, frequency={frequency}.");
                return false;
            }
            if (bitsPerSample != 8 && bitsPerSample != 16 && bitsPerSample != 24 && bitsPerSample != 32)
            {
                Debug.LogError($"[WriteAudioFileUtils] Unsupported bits per sample ({bitsPerSample}) for AIFF. Supported: 8, 16, 24, 32.");
                return false;
            }

            try
            {
                var bytesPerSample = bitsPerSample / 8;
                var dataBytes      = (long)sampleCount * bytesPerSample;
                var numFrames      = sampleCount / channels;

                using (var fileStream = new FileStream(destination, FileMode.Create, FileAccess.Write))
                using (var writer = new BinaryWriter(fileStream))
                {
                    writer.Write(Encoding.ASCII.GetBytes("FORM"));
                    writer.Write(0); // Placeholder for FORM chunk size
                    writer.Write(Encoding.ASCII.GetBytes("AIFF"));

                    writer.Write(Encoding.ASCII.GetBytes("COMM"));
                    WriteBigEndianInt32(writer, 18);
                    WriteBigEndianInt16(writer, (short)channels);
                    WriteBigEndianInt32(writer, numFrames);
                    WriteBigEndianInt16(writer, (short)bitsPerSample);
                    writer.Write(ConvertToIeeeExtended(frequency));

                    writer.Write(Encoding.ASCII.GetBytes("SSND"));
                    WriteBigEndianInt32(writer, (int)(dataBytes + 8)); // 8 bytes for offset + blockSize
                    WriteBigEndianInt32(writer, 0); // offset = 0
                    WriteBigEndianInt32(writer, 0); // blockSize = 0 (AIFF spec when offset is 0)

                    WriteAiffSamplesChunked(writer, samples, sampleCount, bitsPerSample);

                    // IFF chunks must end on an even byte boundary; pad byte is not counted in SSND ckSize
                    // but IS included in the enclosing FORM size.
                    if ((dataBytes & 1L) != 0)
                        writer.Write((byte)0);

                    var totalLength = fileStream.Length;
                    writer.Seek(4, SeekOrigin.Begin);
                    WriteBigEndianInt32(writer, (int)(totalLength - 8));

                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WriteAudioFileUtils] Failed to write AIFF file '{destination}': {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Writes audio data to a WAV (Waveform Audio File Format) file.
        /// </summary>
        /// <param name="samples">The audio samples to write.</param>
        /// <param name="destination">The destination path for the WAV file.</param>
        /// <param name="channels">The number of audio channels.</param>
        /// <param name="frequency">The sample rate in Hertz (Hz).</param>
        /// <param name="bitsPerSample">The number of bits per sample (8, 16, 24 or 32).</param>
        /// <returns>True if the writing succeeds; false otherwise.</returns>
        public static bool WriteWav(float[] samples, string destination, int channels, int frequency, int bitsPerSample)
        {
            return WriteWav(samples, samples != null ? samples.Length : 0, destination, channels, frequency, bitsPerSample);
        }

        /// <summary>
        /// Writes the first <paramref name="sampleCount"/> samples of <paramref name="samples"/> to a
        /// WAV (Waveform Audio File Format) file without allocating a trimmed copy.
        /// </summary>
        /// <param name="samples">Buffer containing interleaved audio samples.</param>
        /// <param name="sampleCount">Number of samples from <paramref name="samples"/> to write.</param>
        /// <param name="destination">The destination path for the WAV file.</param>
        /// <param name="channels">The number of audio channels.</param>
        /// <param name="frequency">The sample rate in Hertz (Hz).</param>
        /// <param name="bitsPerSample">The number of bits per sample (8, 16, 24 or 32).</param>
        /// <returns>True if the writing succeeds; false otherwise.</returns>
        public static bool WriteWav(float[] samples, int sampleCount, string destination, int channels, int frequency, int bitsPerSample)
        {
            if (samples == null || sampleCount < 0 || sampleCount > samples.Length)
            {
                Debug.LogError("[WriteAudioFileUtils] Invalid samples buffer or sampleCount for WAV output.");
                return false;
            }
            if (channels <= 0 || frequency <= 0)
            {
                Debug.LogError($"[WriteAudioFileUtils] Invalid WAV format parameters: channels={channels}, frequency={frequency}.");
                return false;
            }
            if (bitsPerSample != 8 && bitsPerSample != 16 && bitsPerSample != 24 && bitsPerSample != 32)
            {
                Debug.LogError($"[WriteAudioFileUtils] Unsupported bits per sample ({bitsPerSample}) for WAV. Supported: 8, 16, 24, 32.");
                return false;
            }

            try
            {
                var bytesPerSample = bitsPerSample / 8;
                var dataBytes      = (long)sampleCount * bytesPerSample;

                using (var fileStream = new FileStream(destination, FileMode.Create, FileAccess.Write))
                using (var writer = new BinaryWriter(fileStream))
                {
                    writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                    writer.Write(0); // Placeholder for the chunk size
                    writer.Write(Encoding.ASCII.GetBytes("WAVE"));

                    writer.Write(Encoding.ASCII.GetBytes("fmt "));
                    writer.Write(16); // Subchunk1Size
                    // 1 = PCM integer, 3 = IEEE float. The 32-bit branch below writes raw floats,
                    // and declaring those as PCM made players read them as garbage integers.
                    writer.Write((short)(bitsPerSample == 32 ? 3 : 1)); // AudioFormat
                    writer.Write((short)channels);
                    writer.Write((int)frequency);
                    writer.Write((int)(frequency * channels * bytesPerSample)); // ByteRate
                    writer.Write((short)(channels * bytesPerSample)); // BlockAlign
                    writer.Write((short)bitsPerSample);

                    writer.Write(Encoding.ASCII.GetBytes("data"));
                    writer.Write((int)dataBytes); // Subchunk2Size

                    WriteWavSamplesChunked(writer, samples, sampleCount, bitsPerSample);

                    // RIFF chunks must end on an even byte boundary.
                    if ((dataBytes & 1L) != 0)
                        writer.Write((byte)0);

                    var fileSize = fileStream.Length;
                    writer.Seek(4, SeekOrigin.Begin);
                    writer.Write((int)(fileSize - 8));
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WriteAudioFileUtils] Failed to write WAV file '{destination}': {ex.Message}");
                return false;
            }
        }

        #endregion Public API

        #region Private helpers

        // Divisible by 1, 2, 3, and 4 bytes per sample so no sample ever splits across chunk boundaries.
        private const int ChunkBufferBytes = 16380;

        private static void WriteBigEndianInt16(BinaryWriter writer, short value)
        {
            writer.Write((byte)(value >> 8));
            writer.Write((byte)(value & 0xFF));
        }

        private static void WriteBigEndianInt32(BinaryWriter writer, int value)
        {
            writer.Write((byte)(value >> 24));
            writer.Write((byte)(value >> 16));
            writer.Write((byte)(value >> 8));
            writer.Write((byte)(value & 0xFF));
        }

        /// <summary>
        /// Writes AIFF samples (signed, big-endian) in chunks using a single reusable byte buffer
        /// to avoid per-sample managed allocations.
        /// </summary>
        private static void WriteAiffSamplesChunked(BinaryWriter writer, float[] samples, int sampleCount, int bitsPerSample)
        {
            if (sampleCount == 0) return;

            var bytesPerSample  = bitsPerSample / 8;
            var samplesPerChunk = ChunkBufferBytes / bytesPerSample;
            var chunk           = new byte[samplesPerChunk * bytesPerSample];

            var offset = 0;
            while (offset < sampleCount)
            {
                var count = Math.Min(samplesPerChunk, sampleCount - offset);
                var pos   = 0;

                switch (bitsPerSample)
                {
                    case 8:
                        for (var i = 0; i < count; i++)
                            chunk[pos++] = (byte)(sbyte)(Clamp(samples[offset + i]) * sbyte.MaxValue);
                        break;
                    case 16:
                        for (var i = 0; i < count; i++)
                        {
                            var v = (short)(Clamp(samples[offset + i]) * short.MaxValue);
                            chunk[pos++] = (byte)(v >> 8);
                            chunk[pos++] = (byte)(v & 0xFF);
                        }
                        break;
                    case 24:
                        for (var i = 0; i < count; i++)
                        {
                            var v = (int)(Clamp(samples[offset + i]) * 8388607f); // 2^23 - 1
                            chunk[pos++] = (byte)(v >> 16);
                            chunk[pos++] = (byte)(v >> 8);
                            chunk[pos++] = (byte)(v & 0xFF);
                        }
                        break;
                    case 32:
                        for (var i = 0; i < count; i++)
                        {
                            // Multiply in double: int.MaxValue is not representable in float, so a
                            // full-scale sample would round up and overflow to int.MinValue.
                            var v = (int)((double)Clamp(samples[offset + i]) * int.MaxValue);
                            chunk[pos++] = (byte)(v >> 24);
                            chunk[pos++] = (byte)(v >> 16);
                            chunk[pos++] = (byte)(v >> 8);
                            chunk[pos++] = (byte)(v & 0xFF);
                        }
                        break;
                }

                writer.Write(chunk, 0, pos);
                offset += count;
            }
        }

        /// <summary>
        /// Writes WAV samples (little-endian; unsigned 8-bit, signed 16/24-bit PCM, IEEE float 32-bit)
        /// in chunks using a single reusable byte buffer to avoid per-sample managed allocations.
        /// </summary>
        private static void WriteWavSamplesChunked(BinaryWriter writer, float[] samples, int sampleCount, int bitsPerSample)
        {
            if (sampleCount == 0) return;

            var bytesPerSample  = bitsPerSample / 8;
            var samplesPerChunk = ChunkBufferBytes / bytesPerSample;
            var chunk           = new byte[samplesPerChunk * bytesPerSample];

            var offset = 0;
            while (offset < sampleCount)
            {
                var count = Math.Min(samplesPerChunk, sampleCount - offset);
                var pos   = 0;

                switch (bitsPerSample)
                {
                    case 8:
                        for (var i = 0; i < count; i++)
                            chunk[pos++] = (byte)((Clamp(samples[offset + i]) + 1.0f) * 0.5f * byte.MaxValue);
                        break;
                    case 16:
                        for (var i = 0; i < count; i++)
                        {
                            var v = (short)(Clamp(samples[offset + i]) * short.MaxValue);
                            chunk[pos++] = (byte)(v & 0xFF);
                            chunk[pos++] = (byte)((v >> 8) & 0xFF);
                        }
                        break;
                    case 24:
                        for (var i = 0; i < count; i++)
                        {
                            var v = (int)(Clamp(samples[offset + i]) * 8388607f); // 2^23 - 1
                            chunk[pos++] = (byte)(v & 0xFF);
                            chunk[pos++] = (byte)((v >> 8) & 0xFF);
                            chunk[pos++] = (byte)((v >> 16) & 0xFF);
                        }
                        break;
                    case 32:
                        if (BitConverter.IsLittleEndian)
                        {
                            pos = count * sizeof(float);
                            Buffer.BlockCopy(samples, offset * sizeof(float), chunk, 0, pos);
                        }
                        else
                        {
                            for (var i = 0; i < count; i++)
                            {
                                var bits = BitConverter.SingleToInt32Bits(samples[offset + i]);
                                chunk[pos++] = (byte)(bits & 0xFF);
                                chunk[pos++] = (byte)((bits >> 8) & 0xFF);
                                chunk[pos++] = (byte)((bits >> 16) & 0xFF);
                                chunk[pos++] = (byte)((bits >> 24) & 0xFF);
                            }
                        }
                        break;
                }

                writer.Write(chunk, 0, pos);
                offset += count;
            }
        }

        private static byte[] ConvertToIeeeExtended(double value)
        {
            int sign;
            int expon;
            double fMant, fsMant;
            ulong hiMant, loMant;

            if (value < 0)
            {
                sign = 0x8000;
                value *= -1;
            }
            else
            {
                sign = 0;
            }

            if (value == 0)
            {
                expon = 0; hiMant = 0; loMant = 0;
            }
            else
            {
                fMant = Frexp(value, out expon);
                if ((expon > 16384) || !(fMant < 1))
                {   //  Infinity or NaN
                    expon = sign | 0x7FFF; hiMant = 0; loMant = 0; // infinity
                }
                else
                {    // Finite
                    expon += 16382;
                    if (expon < 0)
                    {    // denormalized
                        fMant = Ldexp(fMant, expon);
                        expon = 0;
                    }
                    expon |= sign;
                    fMant = Ldexp(fMant, 32);
                    fsMant = Math.Floor(fMant);
                    hiMant = FloatToUnsigned(fsMant);
                    fMant = Ldexp(fMant - fsMant, 32);
                    fsMant = Math.Floor(fMant);
                    loMant = FloatToUnsigned(fsMant);
                }
            }

            var bytes = new byte[10];

            bytes[0] = (byte)(expon >> 8);
            bytes[1] = (byte)(expon);
            bytes[2] = (byte)(hiMant >> 24);
            bytes[3] = (byte)(hiMant >> 16);
            bytes[4] = (byte)(hiMant >> 8);
            bytes[5] = (byte)(hiMant);
            bytes[6] = (byte)(loMant >> 24);
            bytes[7] = (byte)(loMant >> 16);
            bytes[8] = (byte)(loMant >> 8);
            bytes[9] = (byte)(loMant);

            return bytes;
        }

        private static double Ldexp(double x, int exp)
        {
            return x * Math.Pow(2, exp);
        }

        private static double Frexp(double x, out int exp)
        {
            exp = (int)Math.Floor(Math.Log(x) / Math.Log(2)) + 1;
            return 1 - (Math.Pow(2, exp) - x) / Math.Pow(2, exp);
        }

        private static ulong FloatToUnsigned(double f)
        {
            return ((ulong)(((long)(f - 2147483648.0)) + 2147483647L) + 1);
        }

        /// <summary>
        /// Keeps a sample inside [-1, 1] before it is scaled to an integer. Without this anything
        /// hotter than full scale wraps to the opposite polarity, which sounds far worse than the
        /// clipping it replaces.
        /// </summary>
        private static float Clamp(float sample) => sample > 1f ? 1f : sample < -1f ? -1f : sample;

        #endregion Private helpers
    }
}
