"""Build the optional Windows NVIDIA helper from a local LMB v0.7.0-experimental checkout."""
import argparse
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile


def assemble(tree: Path, destination: Path) -> None:
    module = tree / "apps/larp/src"
    for src in ("nvprofile.rs", "agility.rs", "cpu_guard.rs"):
        if not (module / src).is_file():
            raise FileNotFoundError(module / src)
    destination.parent.mkdir(exist_ok=True)
    destination.write_bytes(
        b'#![windows_subsystem="windows"]\r\n#![allow(dead_code)]\r\n'
        + (module / "nvprofile.rs").read_bytes()
        + b"\r\n" + Path(__file__).with_name("src").joinpath("Heap.rs").read_bytes()
    )


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="Root of a trusted LMB v0.7.0-experimental source checkout")
    args = parser.parse_args()
    source = args.source.resolve(strict=True)
    if not (source / "Cargo.lock").is_file() or not (source / "apps/larp/src/nvprofile.rs").is_file():
        parser.error("Expected the LMB workspace root")
    with tempfile.TemporaryDirectory(prefix="kajn-heap-") as tmp:
        work = Path(tmp) / "lmb"
        if source in work.parents:
            parser.error("Use a temporary directory outside the LMB tree")
        shutil.copytree(source, work, ignore=shutil.ignore_patterns(".git", "target", "test-target", ".vs"))
        assemble(work, work / "apps/larp/src/bin/kajn-heap.rs")
        env = dict(os.environ, RUSTFLAGS="-C target-cpu=x86-64-v3 -Clink-arg=/Brepro",
                   CARGO_PROFILE_DIST_DEBUG="0", CARGO_TARGET_DIR=str(work / "target"))
        subprocess.run(["cargo", "build", "--locked", "--profile", "dist", "-p", "larp",
                        "--bin", "kajn-heap"], cwd=work, env=env, check=True)
        result = (work / "target/dist/kajn-heap.exe").read_bytes()
    output = Path(__file__).resolve().parent / "artifacts/kajn-heap.exe"
    output.parent.mkdir(exist_ok=True)
    output.write_bytes(result)
    print(output, "SHA-256", hashlib.sha256(result).hexdigest().upper())


if __name__ == "__main__":
    main()
