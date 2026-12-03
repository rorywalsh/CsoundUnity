"""Measure the package callbacks with Unity's macOS Mono CLI and the bundled Csound."""
import argparse
import csv
import os
from pathlib import Path
import re
import subprocess
import tarfile
import tempfile
from xml.etree import ElementTree

HERE = Path(__file__).resolve().parent
PACKAGE = HERE.parents[1]
PATHS = ("OnAudioFilterRead", "IAudioGenerator", "RootOutput")
TONE = "Samples~/AudioOutputPath/PathTone.csd"
MAPPING = "Samples~/Diagnostics/Channel Mapping/MappingTone"
CASES = (
    (TONE, 256, 32, False, False),
    (MAPPING + "2.csd", 256, 48, True, True),
    (MAPPING + "2.csd", 256, 32, True, False),
    (MAPPING + "6.csd", 256, 32, True, False),
    (MAPPING + "2.csd", 32, 96, True, True),
)


def build(source, dest, project, template, compiler):
    dest.mkdir()
    flags = [line for line in template.splitlines()
             if not line.startswith(("-out:", "-refout:", "-target:", "-analyzer:", "/analyzer:"))
             and not line.endswith('.cs"')]
    flags = [line.replace("/optimize-", "/optimize+") for line in flags]
    runtime = source / "Runtime"
    nested = {file.parent for file in runtime.rglob("*.asmdef") if file.parent != runtime}
    files = [file for file in sorted(runtime.rglob("*.cs")) if not nested.intersection(file.parents)]
    library = dest / "com.csound.unity.dll"
    runner = dest / "com.csound.unity.tests.exe"
    for extra in (
        ["-target:library", f'-out:"{library}"', *[f'"{file}"' for file in files]],
        ["-target:exe", f'-out:"{runner}"', f'-r:"{library}"', f'"{HERE / "CallbackBench.cs"}"'],
    ):
        rsp = dest / "compile.rsp"
        rsp.write_text("\n".join(flags + extra))
        subprocess.run(["dotnet", compiler, "@" + str(rsp)], cwd=project, check=True)
    config = ElementTree.Element("configuration")
    native = runtime / "macOS/CsoundLib64.bundle/Contents/MacOS/CsoundLib64"
    ElementTree.SubElement(config, "dllmap", dll="CsoundLib64.bundle", target=str(native))
    ElementTree.ElementTree(config).write(str(library) + ".config")
    return runner


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, required=True, help="Imported Unity development project")
    parser.add_argument("--unity", type=Path, required=True, help="Matching Unity.app")
    parser.add_argument("--baseline", required=True, help="Package git revision")
    parser.add_argument("--csv", type=Path, required=True)
    parser.add_argument("--repeats", type=int, default=6)
    args = parser.parse_args()
    if args.repeats < 1:
        parser.error("--repeats must be positive")
    project = args.project.resolve()
    scripting = args.unity.resolve() / "Contents/Resources/Scripting"
    assemblies = scripting / "Managed"
    mono = scripting / "MonoBleedingEdge/bin/mono"
    env = dict(os.environ, MONO_PATH=os.pathsep.join(map(str, [
        assemblies / "UnityEngine", assemblies, project / "Library/ScriptAssemblies"])))
    templates = sorted((project / "Library/Bee/artifacts").glob("*EDbg.dag/com.csound.unity.rsp"))
    template = next((s for file in templates if "-define:UNITY_EDITOR_OSX" in
                     (s := file.read_text(encoding="utf-8-sig")) and str(args.unity.resolve()) in s), None)
    if template is None:
        parser.error("No macOS Editor Bee response file matches this installation.")
    sdk = subprocess.check_output(["dotnet", "--list-sdks"], text=True).splitlines()[-1]
    version, location = re.fullmatch(r"(\S+) \[(.+)\]", sdk).groups()
    compiler = Path(location) / version / "Roslyn/bincore/csc.dll"
    with tempfile.TemporaryDirectory() as tmp:
        work = Path(tmp)
        base = work / "baseline"
        with tempfile.TemporaryFile() as archive:
            subprocess.run(["git", "archive", args.baseline, "Runtime", "Samples~"], cwd=PACKAGE,
                           stdout=archive, check=True)
            archive.seek(0)
            with tarfile.open(fileobj=archive) as tar:
                tar.extractall(base, filter="data")
        builds = {name: (source, build(source, work / name, project, template, compiler))
                  for name, source in [("before", base), ("after", PACKAGE)]}
        digests = {}
        with args.csv.open("x", newline="") as output:
            writer = csv.writer(output)
            writer.writerow("sample frames ksmps monitor named repetition revision path sha256 tap_errors monitor_errors publication_errors median_us p95_us p99_us".split())
            for sample, frames, period, monitor, named in CASES:
                for rep in range(args.repeats):
                    for j in range(len(PATHS)):
                        index = (j + rep) % len(PATHS)
                        for tag in (("after", "before") if (rep + index) % 2 else ("before", "after")):
                            source, runner = builds[tag]
                            command = [mono, runner, source / sample, PATHS[index], str(frames), str(period),
                                       str(monitor), str(named)]
                            run = subprocess.run(command, env=env, capture_output=True, text=True)
                            if run.returncode:
                                raise RuntimeError(run.stdout + run.stderr)
                            line = next(s for s in run.stdout.splitlines() if s.startswith("RESULT,"))
                            digest, taps, monitors, pubs, *timings = line.split(",")[1:]
                            key = (sample, frames, period, monitor, named)
                            if digest != digests.setdefault(key, digest):
                                raise RuntimeError(f"PCM mismatch in {key}, {tag}, {PATHS[index]}")
                            if tag == "after" and (taps, monitors, pubs) != ("0", "0", "0"):
                                raise RuntimeError(f"Snapshot mismatch in {key}, {PATHS[index]}: {line}")
                            writer.writerow([Path(sample).stem, frames, period, monitor, named, rep + 1,
                                             tag, PATHS[index], digest, taps, monitors, pubs, *timings])
                output.flush()
                print(f"{Path(sample).stem} {frames}/{period} complete", flush=True)


if __name__ == "__main__":
    main()
