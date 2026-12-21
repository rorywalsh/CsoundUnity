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
    /// An empty list of resolved includes means nothing was recorded yet, not that the csd has
    /// none. In a build the stored copies are all Csound gets, so a directive that was never
    /// resolved arrives with no file to open. A directive the Editor cannot locate is a different
    /// case: there is nothing to record, and Csound looks it up itself through INCDIR.
    /// </summary>
    public class IncludeStalenessTest
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private string _tempDir;
        private string _onDisk;
        private string _missing;
        private string _late;

        [OneTimeSetUp]
        public void WriteAnIncludeOnDisk()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "CsoundUnityIncludeStaleness");
            Directory.CreateDirectory(_tempDir);
            _onDisk = Path.Combine(_tempDir, "ModePing.udo").Replace('\\', '/');
            _missing = Path.Combine(_tempDir, "NotThere.udo").Replace('\\', '/');
            _late = Path.Combine(_tempDir, "Late.udo").Replace('\\', '/');
            File.WriteAllText(_onDisk, "opcode ModePing, a, kk\n  kf, ka xin\n  xout oscili(ka, kf)\nendop\n");
        }

        [TearDown]
        public void RemoveTheLateInclude()
        {
            if (File.Exists(_late)) File.Delete(_late);
        }

        [OneTimeTearDown]
        public void RemoveTheTempDir()
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        private static bool IsStale(string csdText)
        {
            var obj = new GameObject();
            obj.SetActive(false);
            try
            {
                var component = obj.AddComponent<CsoundUnity>();
                typeof(CsoundUnity).GetField("_csoundString", Fields).SetValue(component, csdText);
                return component.HasStaleIncludedFiles();
            }
            finally
            {
                Object.DestroyImmediate(obj);
            }
        }

        private static string Csd(string orchestra) =>
            "<CsoundSynthesizer>\n<CsOptions>\n-n -d\n</CsOptions>\n<CsInstruments>\n" +
            orchestra +
            "\n</CsInstruments>\n<CsScore>\ne\n</CsScore>\n</CsoundSynthesizer>\n";

        [Test]
        public void Portable_includes_follow_the_csd_and_detect_nested_edits()
        {
            var obj = new GameObject();
            obj.SetActive(false);
            try
            {
                var component = obj.AddComponent<CsoundUnity>();
                const string outer = "#include \"inner.udo\"";
                const string inner = "giValue = 42";
                typeof(CsoundUnity).GetField("_csoundString", Fields).SetValue(component,
                    Csd("#include \"../Shared/outer.udo\""));
                typeof(CsoundUnity).GetField("_includeRootDir", Fields).SetValue(component, ".");
                typeof(CsoundUnity).GetField("_includedFiles", Fields).SetValue(component,
                    new System.Collections.Generic.List<IncludedCsoundFile>
                    {
                        new IncludedCsoundFile { includePath = "../Shared/outer.udo", projectRelativePath = "../Shared/outer.udo", content = outer },
                        new IncludedCsoundFile { includePath = "inner.udo", projectRelativePath = "../Shared/inner.udo", content = inner }
                    });

                foreach (var version in new[] { "old", "new" })
                {
                    var root = Path.Combine(_tempDir, version);
                    var scene = Directory.CreateDirectory(Path.Combine(root, "Demo")).FullName;
                    var shared = Directory.CreateDirectory(Path.Combine(root, "Shared")).FullName;
                    File.WriteAllText(Path.Combine(shared, "outer.udo"), outer);
                    var nested = Path.Combine(shared, "inner.udo");
                    File.WriteAllText(nested, inner);
                    Assert.IsFalse(component.HasStaleIncludedFiles(scene));
                    File.WriteAllText(nested, "giValue = 43");
                    Assert.IsTrue(component.HasStaleIncludedFiles(scene));
                    File.Delete(nested);
                    Assert.IsTrue(component.HasStaleIncludedFiles(scene));
                }
                Assert.That(component.BuildEffectiveCsdString(), Does.Contain(inner).And.Not.Contain("#include"));
            }
            finally
            {
                Object.DestroyImmediate(obj);
            }
        }

        [Test]
        public void An_orchestra_that_declares_an_include_is_stale_while_nothing_is_recorded()
        {
            Assert.That(IsStale(Csd($"#include \"{_onDisk}\"\ninstr 1\nendin")), Is.True);
        }

        [Test]
        public void An_include_the_Editor_cannot_locate_is_not_stale()
        {
            Assert.That(IsStale(Csd($"#include \"{_missing}\"\ninstr 1\nendin")), Is.False);
        }

        [Test]
        public void An_orchestra_without_includes_is_not_stale()
        {
            Assert.That(IsStale(Csd("instr 1\n  out oscili(0.2, 440), oscili(0.2, 440)\nendin")), Is.False);
        }

        [Test]
        public void An_include_inside_a_block_comment_is_not_a_declaration()
        {
            Assert.That(IsStale(Csd($"/*\n#include \"{_onDisk}\"\n*/\ninstr 1\nendin")), Is.False);
        }

        [Test]
        public void An_include_outside_the_orchestra_is_not_a_declaration()
        {
            var csd = "<CsoundSynthesizer>\n<CsOptions>\n-n -d\n</CsOptions>\n" +
                      $"#include \"{_onDisk}\"\n" +
                      "<CsInstruments>\ninstr 1\nendin\n</CsInstruments>\n" +
                      "<CsScore>\ne\n</CsScore>\n</CsoundSynthesizer>\n";
            Assert.That(IsStale(csd), Is.False);
        }

        [Test]
        public void A_csd_with_no_orchestra_section_is_not_stale()
        {
            Assert.That(IsStale("<CsoundSynthesizer>\n</CsoundSynthesizer>\n"), Is.False);
            Assert.That(IsStale(string.Empty), Is.False);
        }

        [Test]
        public void An_include_with_a_trailing_comment_still_counts()
        {
            Assert.That(IsStale(Csd($"#include \"{_onDisk}\" ; the ping\ninstr 1\nendin")), Is.True);
        }

        /// <summary>
        /// A csd with one include it could resolve and one it could not records a single file, and
        /// a list with something in it still has to answer for the directive that resolved to
        /// nothing: the file it names can turn up later, and a build only gets the copies.
        /// </summary>
        [Test]
        public void An_include_that_turns_up_later_is_stale_next_to_one_already_recorded()
        {
            var obj = new GameObject();
            obj.SetActive(false);
            try
            {
                var component = obj.AddComponent<CsoundUnity>();
                var csdText = Csd($"#include \"{_onDisk}\"\n#include \"{_late}\"\ninstr 1\nendin");
                typeof(CsoundUnity).GetField("_csoundString", Fields).SetValue(component, csdText);
                component.ResolveIncludesForFile(Path.Combine(_tempDir, "late.csd"), csdText);

                Assert.That(component.IncludedFiles, Has.Count.EqualTo(1), "only the file that was there");
                Assert.That(component.HasStaleIncludedFiles(), Is.False,
                            "a directive that resolves to nothing leaves nothing to record");

                File.WriteAllText(_late, "opcode Late, i, 0\n xout 1\nendop\n");

                Assert.That(component.HasStaleIncludedFiles(), Is.True,
                            "the file is there now, and the scene has no copy of it");
            }
            finally
            {
                Object.DestroyImmediate(obj);
            }
        }
    }
}
