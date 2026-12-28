#!/usr/bin/env python3
"""Wave A hands-loop real-Unity compile check (offline; no Editor run).

Compiles the REAL sources with the .NET 6 SDK Roslyn csc against the REAL Unity 6000.7.1f1
engine/editor assemblies + project DLLs (reference sets from Unity's own generated
Library/Bee/artifacts/200b0aE.dag/UL.Gameplay.rsp + UL.UI.rsp, read-only):

  A  UL.Gameplay sources (Scripts/Gameplay/**/*.cs, incl. WorldTicker, HandsPromptFormat,
     ShopCounterInteractable, Hand/TrashCollectorInteractable, StashContainerInteractable) against the
     FRESH Unity-built Library/ScriptAssemblies/UL.Core.dll.
  B  UL.UI sources (Scripts/UI/**/*.cs, incl. WorldCycleHud, HudController, HudFormat, PhoneFormat)
     against the fresh UL.Core.dll + the Gameplay assembly just compiled in A.
  C  everything from current sources: Core/Sim + Gameplay + UI in one pass (no Unity-built UL.*.dll).
  D  UL.Core sources alone (sanity: Core compiles).
  E  EditMode fixtures (RecipeBenchTests.cs, VehicleFormatTests.cs, CharterBoardFormatTests.cs, ContactsDossierFormatTests.cs) with -define:UNITY_EDITOR + Core + Gameplay sources (real Unity + NUnit refs).
Exit code 0 when every mode has csc exit 0. Artifacts go to a temp dir.
"""
import glob, os, subprocess, sys, time

ROOT = "/Users/honzanovak/underlord/game"
DAG = os.path.join(ROOT, "Library/Bee/artifacts/200b0aE.dag")
CSC = "/usr/local/share/dotnet/sdk/6.0.400/Roslyn/bincore/csc.dll"
TMP = "/private/var/folders/19/dl08pkqs1hz3fntmd4bzwy580000gn/T/opencode/frankie-hands/real-dlls"
CORE_DLL = os.path.join(ROOT, "Library/ScriptAssemblies/UL.Core.dll")
FOCUS = ["WorldTicker.cs", "Hands/", "HandsPromptFormat.cs", "ShopCounterInteractable.cs", "WorldCycleHud.cs", "HudController.cs", "HudFormat.cs", "PhoneFormat.cs", "ContainerScreen", "RecipeBench", "LabBenchInteractable.cs", "Vehicle", "CharterBoard", "ContactsDossier", "CityTravelService.cs"]

os.makedirs(TMP, exist_ok=True)


def read_refs(rsps):
    keep, seen, defines, skipped = [], set(), [], 0
    for rsp in rsps:
        with open(rsp, encoding="utf-8") as f:
            for line in f:
                line = line.rstrip("\n")
                if line.startswith("-r:"):
                    path = line[3:].strip('"')
                    base = os.path.basename(path)
                    if base.startswith("UL.Core") or base.startswith("UL.Gameplay") or base.startswith("UL.UI"):
                        continue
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


def run(label, sources, out_name, refs):
    out = os.path.join(TMP, out_name)
    args = ["dotnet", CSC, "-nologo", "-target:library", "-out:" + out] + refs + sources
    res = subprocess.run(args, cwd=ROOT, capture_output=True, text=True)
    lines = [l for l in (res.stdout + res.stderr).splitlines() if l.strip()]
    focus = [l for l in lines if any(f in l for f in FOCUS)]
    other = [l for l in lines if not any(f in l for f in FOCUS)]
    print("== %s | %d sources | %d refs | csc exit: %d" % (label, len(sources), len(refs), res.returncode))
    if focus:
        print("   touched-file diagnostics (%d): %s" % (len(focus), "; ".join(focus[:6])))
    else:
        print("   touched-file diagnostics: none")
    if other:
        print("   other diagnostics (%d): %s" % (len(other), "; ".join(other[:6])))
    if res.returncode == 0 and os.path.exists(out):
        print("   output: %s (%d bytes)" % (out, os.path.getsize(out)))
    return res.returncode, out


refs_gameplay, skip_g = read_refs([os.path.join(DAG, "UL.Gameplay.rsp")])
refs_ui, skip_u = read_refs([os.path.join(DAG, "UL.Gameplay.rsp"), os.path.join(DAG, "UL.UI.rsp")])
print("Unity rsps: UL.Gameplay.rsp + UL.UI.rsp (skipped missing refs: %d / %d)" % (skip_g, skip_u))
core_stamp = time.strftime("%Y-%m-%d %H:%M", time.localtime(os.path.getmtime(CORE_DLL)))
print("fresh Unity-built UL.Core.dll: %s" % core_stamp)

core = sorted(glob.glob(os.path.join(ROOT, "Assets/_Project/Scripts/Core/Sim/**/*.cs"), recursive=True))
gameplay = sorted(glob.glob(os.path.join(ROOT, "Assets/_Project/Scripts/Gameplay/**/*.cs"), recursive=True))
ui = sorted(glob.glob(os.path.join(ROOT, "Assets/_Project/Scripts/UI/**/*.cs"), recursive=True))

rc_a, gameplay_out = run("A UL.Gameplay sources (%d) vs fresh Unity-built UL.Core.dll" % len(gameplay),
                         gameplay, "UL.Gameplay.Check.dll", refs_gameplay + ['-r:"%s"' % CORE_DLL])
rc_b, _ = run("B UL.UI sources (%d) vs fresh UL.Core.dll + compiled UL.Gameplay" % len(ui),
              ui, "UL.UI.Check.dll", refs_ui + ['-r:"%s"' % CORE_DLL, '-r:"%s"' % gameplay_out])
rc_c, _ = run("C all sources from disk: Core (%d) + Gameplay (%d) + UI (%d), real Unity DLLs, no UL.*.dll" % (len(core), len(gameplay), len(ui)),
              core + gameplay + ui, "UL.All.Check.dll", refs_ui)
rc_d, _ = run("D UL.Core sources alone (%d)" % len(core), core, "UL.Core.Check.dll", refs_ui)

# E  EditMode fixture compile (RecipeBenchTests.cs under -define:UNITY_EDITOR): real Unity DLLs + Core + Gameplay
#    sources + CoreVerifier's NUnit shim. CoreVerifier itself compiles Tests/EditMode without UNITY_EDITOR (the file
#    is compiled out there), so this mode is the offline stand-in for Unity's UL.Tests.EditMode compile.
editmode_src = [os.path.join(ROOT, "Assets/_Project/Tests/EditMode/RecipeBenchTests.cs"),
                os.path.join(ROOT, "Assets/_Project/Tests/EditMode/VehicleFormatTests.cs"),
                os.path.join(ROOT, "Assets/_Project/Tests/EditMode/CharterBoardFormatTests.cs"),
                os.path.join(ROOT, "Assets/_Project/Tests/EditMode/ContactsDossierFormatTests.cs"),
                os.path.join(ROOT, "Assets/_Project/Tests/EditMode/TestSupport.cs")]
rc_e, _ = run("E EditMode fixtures (RecipeBench/Vehicle/CharterBoard/ContactsDossier, UNITY_EDITOR) + Core + Gameplay sources vs real Unity DLLs (+ NUnit ref from rsps)",
              core + gameplay + editmode_src, "UL.EditMode.RecipeBench.Check.dll", refs_ui + ["-define:UNITY_EDITOR"])

sys.exit(1 if (rc_a or rc_b or rc_c or rc_d or rc_e) else 0)
