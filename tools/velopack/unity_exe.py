#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
# Reads what Unity's Windows player exe (DreamForge.exe of a build) gives Windows beyond calling UnityMain, so that the
# start program launcher.c, which takes its place in a Velopack package, gives the same (pack.sh):
#   - its exports: NvOptimusEnablement and AmdPowerXpressRequestHighPerformance (laptops with two graphics chips start
#     the game on the fast one), D3D12SDKVersion and D3D12SDKPath (Windows loads the Agility SDK the build carries in
#     D3D12/); written as unity_exports.h;
#   - its manifest (resource type 24: DPI awareness, Common Controls, supported Windows versions), written as
#     launcher.manifest.
# Stops with exit 1 when the exe exports anything else, so a new Unity version that adds an export is noticed.
#
#   tools/velopack/unity_exe.py <DreamForge.exe> <output folder>
import struct
import sys
from pathlib import Path

KNOWN = {"NvOptimusEnablement", "AmdPowerXpressRequestHighPerformance", "D3D12SDKVersion", "D3D12SDKPath"}


def main(exe_path, out_dir):
    data = Path(exe_path).read_bytes()
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    if data[pe:pe + 4] != b"PE\0\0":
        sys.exit(f"{exe_path}: not a PE file")
    sections = struct.unpack_from("<H", data, pe + 6)[0]
    optional = pe + 24
    optional_size = struct.unpack_from("<H", data, pe + 20)[0]
    if struct.unpack_from("<H", data, optional)[0] != 0x20B:
        sys.exit(f"{exe_path}: not a 64-bit PE file")
    image_base = struct.unpack_from("<Q", data, optional + 24)[0]
    directories = optional + 112
    table = optional + optional_size

    def offset(rva):
        for i in range(sections):
            s = table + 40 * i
            size, address, _, raw = struct.unpack_from("<IIII", data, s + 8)
            if address <= rva < address + max(size, 1):
                return rva - address + raw
        sys.exit(f"{exe_path}: RVA {rva:#x} lies in no section")

    def text(at):
        return data[at:data.index(b"\0", at)].decode("ascii")

    # Exports: name -> the bytes at its address.
    export_rva = struct.unpack_from("<I", data, directories)[0]
    if export_rva == 0:
        sys.exit(f"{exe_path}: exports nothing (Unity's player exe of 6000.7 exports {sorted(KNOWN)})")
    e = offset(export_rva)
    functions, names_count, functions_rva, names_rva, ordinals_rva = struct.unpack_from("<IIIII", data, e + 20)
    exports = {}
    for i in range(names_count):
        name = text(offset(struct.unpack_from("<I", data, offset(names_rva) + 4 * i)[0]))
        ordinal = struct.unpack_from("<H", data, offset(ordinals_rva) + 2 * i)[0]
        exports[name] = offset(struct.unpack_from("<I", data, offset(functions_rva) + 4 * ordinal)[0])
    if set(exports) != KNOWN:
        sys.exit(f"{exe_path}: exports {sorted(exports)}, launcher.c knows {sorted(KNOWN)}: add the new ones there")

    def dword(name):
        return struct.unpack_from("<I", data, exports[name])[0]

    sdk_path = text(offset(struct.unpack_from("<Q", data, exports["D3D12SDKPath"])[0] - image_base))

    # Resources: the first entry of type 24 (the manifest), three levels deep (type, name, language).
    resource_rva = struct.unpack_from("<I", data, directories + 16)[0]
    root = offset(resource_rva)

    def entries(directory):
        named, numbered = struct.unpack_from("<HH", data, directory + 12)
        for i in range(named + numbered):
            yield struct.unpack_from("<II", data, directory + 16 + 8 * i)

    manifest = None
    for ident, target in entries(root):
        if ident == 24 and target & 0x80000000:
            names = root + (target & 0x7FFFFFFF)
            _, name_target = next(entries(names))
            languages = root + (name_target & 0x7FFFFFFF)
            _, leaf = next(entries(languages))
            leaf_rva, leaf_size = struct.unpack_from("<II", data, root + leaf)
            manifest = data[offset(leaf_rva):offset(leaf_rva) + leaf_size]
    if manifest is None:
        sys.exit(f"{exe_path}: has no manifest")

    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    (out / "launcher.manifest").write_bytes(manifest)
    escaped = sdk_path.replace("\\", "\\\\").replace('"', '\\"')
    (out / "unity_exports.h").write_text(
        f"// Written by tools/velopack/unity_exe.py from {Path(exe_path).name}.\n"
        f"#define UNITY_NV_OPTIMUS_ENABLEMENT {dword('NvOptimusEnablement')}u\n"
        f"#define UNITY_AMD_POWER_XPRESS {dword('AmdPowerXpressRequestHighPerformance')}\n"
        f"#define UNITY_D3D12_SDK_VERSION {dword('D3D12SDKVersion')}u\n"
        f'#define UNITY_D3D12_SDK_PATH "{escaped}"\n')
    print(f"exports: NvOptimusEnablement {dword('NvOptimusEnablement')}, AmdPowerXpressRequestHighPerformance "
          f"{dword('AmdPowerXpressRequestHighPerformance')}, D3D12SDKVersion {dword('D3D12SDKVersion')}, "
          f"D3D12SDKPath {sdk_path!r}; manifest {len(manifest)} bytes")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit("usage: unity_exe.py <DreamForge.exe> <output folder>")
    main(sys.argv[1], sys.argv[2])
