#!/usr/bin/env python3
r"""Makes E3Next's Hailstone add-on files for a GitHub release, from a built E3 folder.

  python tools/hailstone_release.py
  python tools/hailstone_release.py --unsigned --from <e3 folder> --version 1.55.3

The version is E3Next's AssemblyFileVersion, the E3 folder E3BuildDest, and the manifest is signed with
author.key in ~/hailstone-keys (%USERPROFILE%\hailstone-keys on Windows; --keys for another folder), made the
first time. Keep that key once E3 is released: players' clients accept updates only under the key it was first
signed with.

Hailstone runs E3 inside the HSMono plugin, as a hosted add-on: the add-on manager installs it into
plugins/hsmono/apps/e3/. This writes, into hailstone-release/<version>/release/:

  e3-<version>.zip              for any platform: E3's .NET assemblies and data (Linux and macOS, where Mono uses the
                                system's libsqlite3)
  e3-<version>-windows-x64.zip  the same, and libs/64bit/sqlite3.dll (the client installs one package: the player's
                                platform's, else the "any" one, so this one is whole)
  hailstone-addon.txt           the manifest, signed

Upload all three to the E3Next release beside e3.zip (MacroQuest's, unchanged). The client reads the newest
release's hailstone-addon.txt, so every release from now on carries these three files.

The client refuses a hosted add-on that holds a program or a native library for another platform, so these stay out:
the tools (each *.exe with its own .exe.config, and E3Next.png, which only they use), the libraries only the tools
use (every .dll that E3.dll does not reach through its assembly references, with its .dll.config), libs/ but for
64bit/sqlite3.dll,
MacroQuest's zips (e3.zip, config.zip) and HSMono's per-character copies (characters/).

Needs a checkout of the Hailstone client (--client, default HAILSTONE_CLIENT, else ../EQ/hailstone-client beside this
repository) for tools/make_addon_simple.py, which packages, signs and checks the signature, and its built
hailstone_sign.
"""

import argparse
import os
import re
import shutil
import subprocess
import sys
import tempfile

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# Left out at the top of the E3 folder (names compared without case: the folder may come from Windows).
SKIP_DIRS = {"characters", "libs"}
SKIP_FILES = {"e3.zip", "config.zip", "e3next.png"}
# What of libs/ the Windows package takes.
WINDOWS_LIBS = ("sqlite3.dll", "sqlite3.def")


def die(message):
    sys.exit(f"hailstone_release.py: {message}")


def e3_version():
    # E3 reports its file version (Setup.cs reads it with FileVersionInfo), so the add-on's is that one, its fourth
    # part dropped: a manifest's version has three.
    path = os.path.join(REPO, "E3Next", "Properties", "AssemblyInfo.cs")
    try:
        with open(path, encoding="utf-8-sig") as f:
            found = re.search(r'^\s*\[assembly:\s*AssemblyFileVersion\("(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?"\)\]', f.read(),
                              re.MULTILINE)
    except OSError as e:
        die(f"cannot read {path} for the version ({e}): give --version")
    if not found:
        die(f"no AssemblyFileVersion(\"a.b.c.d\") in {path}: give --version")
    if found.group(4) and int(found.group(4)) != 0:
        die(f"AssemblyFileVersion {'.'.join(found.groups())} has a fourth part, which an add-on's version cannot "
            "carry: give --version")
    return ".".join(str(int(part)) for part in found.groups()[:3])


def find_sign(client):
    # Only this system's program: a checkout shared between Linux and Windows holds both builds, and Linux's
    # build/hailstone_sign does not run on Windows (WinError 193).
    name = "hailstone_sign.exe" if os.name == "nt" else "hailstone_sign"
    for folder in ("build", os.path.join("build", "x64", "Release"), os.path.join("build", "x64", "RelWithDebInfo"),
                   os.path.join("build", "x64", "Debug")):
        path = os.path.join(client, folder, name)
        if os.path.isfile(path):
            return path
    return None


def assembly_refs(path):
    """The names of the assemblies a .NET assembly references (its AssemblyRef table, ECMA-335 II.22.5), or None
    when the file is not one."""
    import struct
    with open(path, "rb") as f:
        data = f.read()
    u16 = lambda o: struct.unpack_from("<H", data, o)[0]
    u32 = lambda o: struct.unpack_from("<I", data, o)[0]
    try:
        if data[:2] != b"MZ":
            return None
        pe = u32(0x3C)
        if data[pe:pe + 4] != b"PE\0\0":
            return None
        sections, opt_size = u16(pe + 6), u16(pe + 20)
        opt = pe + 24
        dirs = opt + (96 if u16(opt) == 0x10B else 112)
        if u32(opt + (92 if u16(opt) == 0x10B else 108)) <= 14:
            return None
        cli_rva = u32(dirs + 14 * 8)
        if not cli_rva:
            return None
        table = opt + opt_size

        def offset(rva):
            for i in range(sections):
                s = table + i * 40
                va, raw_size, raw = u32(s + 12), u32(s + 16), u32(s + 20)
                if va <= rva < va + max(raw_size, u32(s + 8)):
                    return rva - va + raw
            raise ValueError("RVA outside the sections")

        root = offset(u32(offset(cli_rva) + 8))
        if u32(root) != 0x424A5342:
            return None
        o = root + 16 + u32(root + 12)   # past the version string: flags, then the stream count
        count, o = u16(o + 2), o + 4
        streams = {}
        for _ in range(count):
            end = data.index(b"\0", o + 8)
            streams[data[o + 8:end].decode("ascii")] = (root + u32(o), u32(o + 4))
            o = o + 8 + ((end - (o + 8) + 1 + 3) & ~3)
        tables_at = streams.get("#~", streams.get("#-"))[0]
        strings_at = streams["#Strings"][0]
        heaps = data[tables_at + 6]
        valid = struct.unpack_from("<Q", data, tables_at + 8)[0]
        rows, o = {}, tables_at + 24
        for t in range(64):
            if valid >> t & 1:
                rows[t], o = u32(o), o + 4
        if heaps & 0x40:
            o += 4   # extra data (an uncompressed #- stream)
        if 0x23 not in rows:
            return []
        n = lambda t: rows.get(t, 0)
        string, guid, blob = (4 if heaps & 1 else 2), (4 if heaps & 2 else 2), (4 if heaps & 4 else 2)
        idx = lambda t: 2 if n(t) < 1 << 16 else 4
        coded = lambda tables, bits: 2 if max(n(t) for t in tables) < 1 << (16 - bits) else 4
        tdor = coded((0x02, 0x01, 0x1B), 2)
        hca = coded((0x06, 0x04, 0x01, 0x02, 0x08, 0x09, 0x0A, 0x00, 0x0E, 0x17, 0x14, 0x11, 0x1A, 0x1B, 0x20,
                     0x23, 0x26, 0x27, 0x28, 0x2A, 0x2C, 0x2B), 5)
        mdor = coded((0x06, 0x0A), 1)
        # Each table's row size up to AssemblyRef (0x23), in table order.
        size = {
            0x00: 2 + string + 3 * guid,
            0x01: coded((0x00, 0x1A, 0x23, 0x01), 2) + 2 * string,
            0x02: 4 + 2 * string + tdor + idx(0x04) + idx(0x06),
            0x03: idx(0x04),
            0x04: 2 + string + blob,
            0x05: idx(0x06),
            0x06: 8 + string + blob + idx(0x08),
            0x07: idx(0x08),
            0x08: 4 + string,
            0x09: idx(0x02) + tdor,
            0x0A: coded((0x02, 0x01, 0x1A, 0x06, 0x1B), 3) + string + blob,
            0x0B: 2 + coded((0x04, 0x08, 0x17), 2) + blob,
            0x0C: hca + coded((0x06, 0x0A), 3) + blob,
            0x0D: coded((0x04, 0x08), 1) + blob,
            0x0E: 2 + coded((0x02, 0x06, 0x20), 2) + blob,
            0x0F: 6 + idx(0x02),
            0x10: 4 + idx(0x04),
            0x11: blob,
            0x12: idx(0x02) + idx(0x14),
            0x13: idx(0x14),
            0x14: 2 + string + tdor,
            0x15: idx(0x02) + idx(0x17),
            0x16: idx(0x17),
            0x17: 2 + string + blob,
            0x18: 2 + idx(0x06) + coded((0x14, 0x17), 1),
            0x19: idx(0x02) + 2 * mdor,
            0x1A: string,
            0x1B: blob,
            0x1C: 2 + coded((0x04, 0x06), 1) + string + idx(0x1A),
            0x1D: 4 + idx(0x04),
            0x1E: 8,
            0x1F: 4,
            0x20: 16 + blob + 2 * string,
            0x21: 4,
            0x22: 12,
        }
        for t in range(0x23):
            o += n(t) * size[t]
        names = []
        for _ in range(n(0x23)):
            at = o + 12 + blob
            name = u32(at) if string == 4 else u16(at)
            end = data.index(b"\0", strings_at + name)
            names.append(data[strings_at + name:end].decode("utf-8"))
            o += 12 + 2 * blob + 2 * string
        return names
    except (struct.error, ValueError, KeyError, TypeError, IndexError):
        return None


def reached_assemblies(source, start):
    """The .dll files at the top of source that start (E3.dll) references, directly or through each other, by
    lowercase file name. The framework's assemblies are not there, so they end the walk."""
    dlls = {e.lower(): e for e in os.listdir(source) if e.lower().endswith(".dll")}
    reached, todo = set(), [start.lower()]
    while todo:
        name = todo.pop()
        if name in reached or name not in dlls:
            continue
        reached.add(name)
        refs = assembly_refs(os.path.join(source, dlls[name]))
        if refs is None:
            die(f"{dlls[name]} is not a .NET assembly this can read: cannot tell what it needs")
        todo.extend(f"{r.lower()}.dll" for r in refs)
    return reached


def stage_any(source, to):
    os.makedirs(to)
    entries = sorted(os.listdir(source))
    e3_dll = next(e for e in entries if e.lower() == "e3.dll")
    reached = reached_assemblies(source, e3_dll)
    # Left out with what goes with them: the programs, and the libraries only they use (none that E3.dll reaches
    # through its references; E3 loads no assembly by name). <file>.config goes with <file>; one whose program or
    # library is not there is kept.
    dropped = {e.lower() for e in entries if os.path.isfile(os.path.join(source, e)) and
               (e.lower().endswith(".exe") or (e.lower().endswith(".dll") and e.lower() not in reached))}
    for entry in entries:
        path = os.path.join(source, entry)
        low = entry.lower()
        if os.path.isdir(path):
            if low not in SKIP_DIRS and not entry.startswith("."):
                shutil.copytree(path, os.path.join(to, entry))
        elif low in SKIP_FILES or low in dropped or (low.endswith(".config") and low[:-len(".config")] in dropped):
            print(f"left out: {entry}", flush=True)
        else:
            shutil.copy2(path, os.path.join(to, entry))


def libs_folder(source, bits):
    # libs/64bit as it is on disk, whatever its case.
    for libs in os.listdir(source):
        if libs.lower() == "libs" and os.path.isdir(os.path.join(source, libs)):
            for sub in os.listdir(os.path.join(source, libs)):
                if sub.lower() == bits:
                    return os.path.join(source, libs, sub)
    return None


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--from", dest="source", default=os.environ.get("E3BuildDest"),
                    help="the built E3 folder, with libs/64bit/sqlite3.dll (default: E3BuildDest)")
    ap.add_argument("--version", help="default: AssemblyFileVersion in E3Next/Properties/AssemblyInfo.cs, as a.b.c")
    ap.add_argument("--keys", default=os.path.join(os.path.expanduser("~"), "hailstone-keys"),
                    help="the folder holding author.key, the secret key the manifest is signed with, made when "
                    "missing (default: hailstone-keys in the home folder)")
    ap.add_argument("--unsigned", action="store_true", help="a build to look at, not to publish")
    ap.add_argument("--host-version", default="10.0.0", help="the oldest HSMono it runs in (default 10.0.0)")
    ap.add_argument("--host-source", default="RekkasGit/HSMono", help="where the client finds HSMono")
    ap.add_argument("--min-client", default="0.7.7", help="the oldest Hailstone it works with (default 0.7.7)")
    ap.add_argument("--client", default=os.environ.get("HAILSTONE_CLIENT",
                                                       os.path.join(os.path.dirname(REPO), "EQ", "hailstone-client")),
                    help="a Hailstone client checkout (default: HAILSTONE_CLIENT, else ../EQ/hailstone-client)")
    ap.add_argument("--sign", default=os.environ.get("HAILSTONE_SIGN"),
                    help="hailstone_sign (default: HAILSTONE_SIGN, else the client's build)")
    ap.add_argument("--out", help="default: hailstone-release/<version> in this repository (the files go in its "
                    "release/ folder)")
    a = ap.parse_args()

    if not a.source:
        die("no E3 folder: give --from, or set E3BuildDest")
    source = os.path.abspath(a.source)
    if not os.path.isdir(source):
        die(f"{source} is not a folder")
    if not any(name.lower() == "e3.dll" for name in os.listdir(source)):
        die(f"{source} has no E3.dll: is it the built E3 folder?")
    lib64 = libs_folder(source, "64bit")
    if not lib64 or not os.path.isfile(os.path.join(lib64, "sqlite3.dll")):
        die(f"{source} has no libs/64bit/sqlite3.dll, which the Windows package needs")

    version = a.version or e3_version()
    make_addon = os.path.join(a.client, "tools", "make_addon_simple.py")
    if not os.path.isfile(make_addon):
        die(f"no {make_addon}: give --client, or set HAILSTONE_CLIENT to a Hailstone checkout")
    sign = None
    if not a.unsigned:
        sign = a.sign or find_sign(a.client)
        if not sign or not os.path.isfile(sign):
            die("no hailstone_sign: build the client's hailstone_sign target, or give --sign")

    out = os.path.abspath(a.out or os.path.join(REPO, "hailstone-release", version))
    if os.path.commonpath([out, source]) == source:
        die(f"--out {out} is inside {source}")

    with tempfile.TemporaryDirectory(prefix="e3-hailstone-") as stage:
        any_dir = os.path.join(stage, "any")
        win_dir = os.path.join(stage, "windows-x64")
        stage_any(source, any_dir)
        shutil.copytree(any_dir, win_dir)
        os.makedirs(os.path.join(win_dir, "libs", "64bit"))
        for name in WINDOWS_LIBS:
            if os.path.isfile(os.path.join(lib64, name)):
                shutil.copy2(os.path.join(lib64, name), os.path.join(win_dir, "libs", "64bit", name))

        # make_addon_simple.py empties <out>/release, packages, signs with <keys>/author.key (making it the first
        # time) and verifies, then prints where the release and the key are.
        command = [sys.executable, make_addon, "--name", "e3", "--kind", "hosted", "--version", version,
                   "--host", f"hsmono:{a.host_version}@{a.host_source}", "--slot", "apps",
                   "--min-client", a.min_client, "--author", "RekkasGit",
                   "--description", "E3Next, run inside HSMono.",
                   # Hailstone asks the player where to add this to InGame.cfg (an older one skips the record).
                   "--ingame", "/mono e3",
                   "--dir", any_dir, "--platform", f"windows-x64={win_dir}", "--out", out, "--keys", a.keys]
        if sign:
            command += ["--bin", os.path.dirname(os.path.abspath(sign))]
        else:
            command += ["--unsigned"]
        if subprocess.run(command).returncode != 0:
            die("make_addon_simple.py stopped (above)")

    release = os.path.join(out, "release")
    print(f"\nE3 {version} for Hailstone is in {release}:")
    for name in sorted(os.listdir(release)):
        print(f"  {name}  {os.path.getsize(os.path.join(release, name))} bytes")
    if sign:
        print("Upload all three to the E3Next release (beside e3.zip), published, not a draft or pre-release.")
    else:
        print("Not signed: run again without --unsigned before publishing.")

if __name__ == "__main__":
    main()
