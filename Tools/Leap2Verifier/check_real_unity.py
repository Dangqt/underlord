#!/usr/bin/env python3
"""Leap 2 real-Unity compile check (offline; no Editor run).

Compiles the real sources under
  game/Assets/_Project/Scripts/Gameplay/Interactables/Leap2/*.cs   (Leap 2 interactables)
  game/Assets/_Project/Scripts/UI/{HudFormat,PhoneFormat,DigestFormat}.cs   (event feed formatters)
with the Roslyn csc from the .NET 6 SDK against the REAL Unity 6000.7.1f1 engine/editor
assemblies + project DLLs (reference set taken from Unity's own generated
Library/Bee/artifacts/200b0aE.dag/UL.Gameplay.rsp + UL.UI.rsp, read-only).

Modes:
  A  (always) real Unity DLLs + real Core sources + the 6 Leap 2 files + MinigameDirector shim.
  A2 (always) whole UL.Gameplay assembly: every real Gameplay/**/*.cs + real Core sources.
  A3 (always) whole UL.UI assembly: every real UI/**/*.cs + real Gameplay/**/*.cs + real Core
     sources (the reference set of the UI files under test, compiled where they ship).
  B  (when Library/ScriptAssemblies/UL.Core.dll carries the four GameManager L5-L7 methods)
     the 6 Leap 2 files against the REAL Unity-built UL.Core.dll + MinigameDirector shim; a stale
     UL.Core.dll is reported as SKIPPED(stale), never as a pass.

Usage: python3 game/Tools/Leap2Verifier/check_real_unity.py
Exit code 0 when every executed mode has csc exit 0. Output artifacts go to a temp dir.
"""
import glob, os, subprocess, sys, time

ROOT = "/Users/honzanovak/underlord/game"
DAG = os.path.join(ROOT, "Library/Bee/artifacts/200b0aE.dag")
GAMEPLAY_RSP = os.path.join(DAG, "UL.Gameplay.rsp")
UI_RSP = os.path.join(DAG, "UL.UI.rsp")
CSC = "/usr/local/share/dotnet/sdk/6.0.400/Roslyn/bincore/csc.dll"
TMP = "/private/var/folders/19/dl08pkqs1hz3fntmd4bzwy580000gn/T/opencode/frankie-leap2/real-unity"
LEAP2 = os.path.join(ROOT, "Assets/_Project/Scripts/Gameplay/Interactables/Leap2")
CONTRACT = ["TryUpgradeLab", "TryBribePillar", "TryDispatchConvoy", "TryPlaceWiretap"]
TOUCHED_UI = ["UI/PhoneFormat.cs", "UI/HudFormat.cs", "UI/DigestFormat.cs"]

os.makedirs(TMP, exist_ok=True)


def read_refs(rsps):
    keep = []
    seen = set()
    defines = []
    skipped = 0
    for rsp in rsps:
        with open(rsp, encoding="utf-8") as f:
            for line in f:
                line = line.rstrip("\n")
                if line.startswith("-r:"):
                    path = line[3:].strip('"')
                    base = os.path.basename(path)
                    if base.startswith("UL.Core") or base.startswith("UL.Gameplay") or base.startswith("UL.UI"):
                        continue  # compiled from source (A/A2/A3) or referenced explicitly (B)
                    if not os.path.exists(path if os.path.isabs(path) else os.path.join(ROOT, path)):
                        skipped += 1
                        continue
                    if path in seen:
                        continue
                    seen.add(path)
                    keep.append(line)
                elif line.startswith("-define:") or line.startswith("-langversion:") or line.startswith("/nowarn:") or line.startswith("/utf8output"):
                    if line not in defines:
                        defines.append(line)
    return defines + keep, skipped


def run(label, sources, out_name, refs, extra_refs, focus):
    out = os.path.join(TMP, out_name)
    args = ["dotnet", CSC, "-nologo", "-target:library", "-out:" + out] + refs + extra_refs + sources
    res = subprocess.run(args, cwd=ROOT, capture_output=True, text=True)
    text = (res.stdout + res.stderr).strip()
    lines = [l for l in text.splitlines() if l.strip()]
    focus_diags = [l for l in lines if any(f in l for f in focus)]
    other = [l for l in lines if not any(f in l for f in focus)]
    print("== %s | %d sources | %d refs | csc exit: %d" % (label, len(sources), len(refs) + len(extra_refs), res.returncode))
    if focus_diags:
        print("   touched-file diagnostics (%d):" % len(focus_diags))
        for l in focus_diags[:20]:
            print("   " + l)
    else:
        print("   touched-file diagnostics: none (%s)" % ", ".join(os.path.basename(f) for f in focus))
    if other:
        print("   other diagnostics (%d):" % len(other))
        for l in other[:12]:
            print("   " + l)
    if res.returncode == 0 and os.path.exists(out):
        print("   output: %s (%d bytes)" % (out, os.path.getsize(out)))
    return res.returncode


shim = os.path.join(TMP, "MinigameDirectorShim.cs")
with open(shim, "w", encoding="utf-8") as f:
    f.write("// Leap2Verifier compile shim: the real MinigameDirector lives in Scripts/Gameplay/Minigames\n"
            "// (not compiled here); the Leap 2 interactables only read its IsActive flag.\n"
            "namespace Underlord.Gameplay { public static class MinigameDirector { public static bool IsActive { get { return false; } } } }\n")

leap2 = sorted(glob.glob(os.path.join(LEAP2, "*.cs")))
core = sorted(glob.glob(os.path.join(ROOT, "Assets/_Project/Scripts/Core/Sim/**/*.cs"), recursive=True))
gameplay = sorted(glob.glob(os.path.join(ROOT, "Assets/_Project/Scripts/Gameplay/**/*.cs"), recursive=True))
ui = sorted(glob.glob(os.path.join(ROOT, "Assets/_Project/Scripts/UI/**/*.cs"), recursive=True))

refs_gameplay, skipped_g = read_refs([GAMEPLAY_RSP])
refs_ui, skipped_u = read_refs([GAMEPLAY_RSP, UI_RSP])
print("Unity rsps: %s + %s (skipped missing refs: %d / %d)" % (GAMEPLAY_RSP, UI_RSP, skipped_g, skipped_u))

rc_a = run("A real Unity DLLs + real Core (%d) + Leap 2 (%d) + MinigameDirector shim" % (len(core), len(leap2)),
           core + leap2 + [shim], "Leap2RealUnity_CoreSources.dll", refs_gameplay, [], ["Interactables/Leap2/"])
rc_a2 = run("A2 whole UL.Gameplay assembly: real Gameplay (%d incl. Leap 2) + real Core (%d)" % (len(gameplay), len(core)),
            core + gameplay, "UL.Gameplay.WholeAssembly.dll", refs_gameplay, [], ["Interactables/Leap2/"])
rc_a3 = run("A3 whole UL.UI assembly: real UI (%d incl. PhoneFormat/HudFormat/DigestFormat) + real Gameplay (%d) + real Core (%d)" % (len(ui), len(gameplay), len(core)),
            core + gameplay + ui, "UL.UI.WholeAssembly.dll", refs_ui, [], TOUCHED_UI)

core_dll = os.path.join(ROOT, "Library/ScriptAssemblies/UL.Core.dll")
with open(core_dll, "rb") as f:
    raw = f.read()
stamp = time.strftime("%Y-%m-%d %H:%M", time.localtime(os.path.getmtime(core_dll)))
missing = [m for m in CONTRACT if m.encode() not in raw]
if missing:
    print("== B real Unity DLLs + real Library/ScriptAssemblies/UL.Core.dll (%s): SKIPPED (stale Unity-built UL.Core.dll, missing %s)" % (stamp, ", ".join(missing)))
    rc_b = 0
else:
    rc_b = run("B real Unity DLLs + real UL.Core.dll (%s) + Leap 2 (%d) + MinigameDirector shim" % (stamp, len(leap2)),
               leap2 + [shim], "Leap2RealUnity_RealCoreDll.dll", refs_gameplay, ['-r:"%s"' % core_dll], ["Interactables/Leap2/"])

sys.exit(1 if (rc_a != 0 or rc_a2 != 0 or rc_a3 != 0 or rc_b != 0) else 0)
