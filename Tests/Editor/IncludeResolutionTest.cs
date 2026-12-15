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

using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Csound.Unity.Tests
{
    /// <summary>
    /// A build compiles the copies stored in the scene, so which file each <c>#include</c> stands
    /// for is decided here, in the Editor. Two files whose directives read the same text have to
    /// stay apart, and one file reached through two directives has to be stored once.
    /// </summary>
    public class IncludeResolutionTest
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private string _tempDir;

        [SetUp]
        public void WriteTheIncludeTree()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "CsoundUnityIncludeResolution").Replace('\\', '/');
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);

            // Two folders, one directive text: "common.udo" means a different file in each.
            Directory.CreateDirectory(Path.Combine(_tempDir, "A"));
            Directory.CreateDirectory(Path.Combine(_tempDir, "B"));
            Write("A/one.udo", "#include \"common.udo\"\n");
            Write("A/common.udo", "opcode FromA, i, 0\n xout 1\nendop\n");
            Write("B/two.udo", "#include \"common.udo\"\n");
            Write("B/common.udo", "opcode FromB, i, 0\n xout 2\nendop\n");

            // One file two directives reach: straight from the csd, and from inside Air.udo.
            Directory.CreateDirectory(Path.Combine(_tempDir, "Shared"));
            Write("Shared/SoftLimit.udo", "opcode SoftLimit, a, a\n ain xin\n xout tanh(ain)\nendop\n");
            Write("Shared/Air.udo", "#include \"SoftLimit.udo\"\nopcode Air, a, k\n kf xin\n xout SoftLimit(oscili(1, kf))\nendop\n");
        }

        [TearDown]
        public void RemoveTheIncludeTree()
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        private void Write(string relativePath, string content) =>
            File.WriteAllText(Path.Combine(_tempDir, relativePath), content);

        private static string Csd(string orchestra) =>
            "<CsoundSynthesizer>\n<CsOptions>\n-n -d\n</CsOptions>\n<CsInstruments>\n" +
            orchestra +
            "\n</CsInstruments>\n<CsScore>\ne\n</CsScore>\n</CsoundSynthesizer>\n";

        /// <summary>
        /// Resolves <paramref name="orchestra"/> as the orchestra of a csd sitting in the temp
        /// tree, and hands back the component so the caller can read what it recorded.
        /// </summary>
        private CsoundUnity Resolve(GameObject host, string orchestra)
        {
            var component = host.AddComponent<CsoundUnity>();
            var csdText = Csd(orchestra);
            typeof(CsoundUnity).GetField("_csoundString", Fields).SetValue(component, csdText);
            component.ResolveIncludesForFile(Path.Combine(_tempDir, "test.csd"), csdText);
            return component;
        }

        private static GameObject Host()
        {
            var obj = new GameObject();
            obj.SetActive(false);
            return obj;
        }

        [Test]
        public void Two_files_whose_directives_read_the_same_text_are_both_recorded()
        {
            var host = Host();
            try
            {
                var component = Resolve(host, "#include \"A/one.udo\"\n#include \"B/two.udo\"\ninstr 1\nendin");
                var paths = new System.Collections.Generic.List<string>();
                foreach (var inc in component.IncludedFiles)
                    paths.Add(inc.projectRelativePath.Replace('\\', '/'));

                Assert.That(paths, Has.Count.EqualTo(4), "four files: two wrappers and the two they include");
                Assert.That(paths, Has.Some.EndsWith("/A/common.udo"));
                Assert.That(paths, Has.Some.EndsWith("/B/common.udo"));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Each_of_those_files_is_expanded_where_its_own_directive_is()
        {
            var host = Host();
            try
            {
                var component = Resolve(host, "#include \"A/one.udo\"\n#include \"B/two.udo\"\ninstr 1\nendin");
                var effective = component.BuildEffectiveCsdString();

                Assert.That(effective, Does.Contain("opcode FromA"));
                Assert.That(effective, Does.Contain("opcode FromB"));
                Assert.That(effective, Does.Not.Contain("#include"));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void A_file_two_directives_reach_is_recorded_once_and_expanded_once()
        {
            var host = Host();
            try
            {
                var component = Resolve(host, "#include \"Shared/Air.udo\"\n#include \"Shared/SoftLimit.udo\"\ninstr 1\nendin");
                var softLimits = 0;
                foreach (var inc in component.IncludedFiles)
                {
                    if (inc.projectRelativePath.Replace('\\', '/').EndsWith("/Shared/SoftLimit.udo"))
                        softLimits++;
                }
                Assert.That(softLimits, Is.EqualTo(1), "the same file stored twice bloats every scene that includes it");

                var effective = component.BuildEffectiveCsdString();
                Assert.That(CountOf(effective, "opcode SoftLimit"), Is.EqualTo(1),
                            "a second copy would be a duplicate opcode definition");
                Assert.That(effective, Does.Contain("opcode Air"));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        /// <summary>
        /// A scene saved by 4.0.0-alpha.3 stored the same file under two directives and no include
        /// root, and it has to keep compiling until it is saved again: the directive the root would
        /// resolve falls back to the directive index, and the nested one resolves from the folder
        /// of the file that holds it.
        /// </summary>
        [Test]
        public void A_scene_serialized_before_the_include_root_existed_still_expands()
        {
            const string shared = "Assets/Samples/CsoundUnity/4.0.0-alpha.3/Procedural Sound Effects/Shared/";
            var air = "#include \"SoftLimit.udo\"\nopcode Air, a, k\n kf xin\n xout SoftLimit(oscili(1, kf))\nendop\n";
            var softLimit = "opcode SoftLimit, a, a\n ain xin\n xout tanh(ain)\nendop\n";

            var host = Host();
            try
            {
                var component = host.AddComponent<CsoundUnity>();
                var csdText = Csd("#include \"../Shared/Air.udo\"\n#include \"../Shared/SoftLimit.udo\"\ninstr 1\nendin");
                typeof(CsoundUnity).GetField("_csoundString", Fields).SetValue(component, csdText);
                typeof(CsoundUnity).GetField("_includedFiles", Fields).SetValue(
                    component,
                    new System.Collections.Generic.List<IncludedCsoundFile>
                    {
                        new IncludedCsoundFile { includePath = "../Shared/Air.udo",       projectRelativePath = shared + "Air.udo",       content = air },
                        new IncludedCsoundFile { includePath = "SoftLimit.udo",           projectRelativePath = shared + "SoftLimit.udo", content = softLimit },
                        new IncludedCsoundFile { includePath = "../Shared/SoftLimit.udo", projectRelativePath = shared + "SoftLimit.udo", content = softLimit },
                    });

                var effective = component.BuildEffectiveCsdString();

                Assert.That(effective, Does.Contain("opcode Air"));
                Assert.That(CountOf(effective, "opcode SoftLimit"), Is.EqualTo(1));
                Assert.That(effective, Does.Not.Contain("#include"));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static int CountOf(string text, string needle)
        {
            var count = 0;
            var at = text.IndexOf(needle, System.StringComparison.Ordinal);
            while (at >= 0)
            {
                count++;
                at = text.IndexOf(needle, at + needle.Length, System.StringComparison.Ordinal);
            }
            return count;
        }
    }
}
