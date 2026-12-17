// GPL-3.0-or-later. Appended to upstream apps/larp/src/nvprofile.rs in an
// isolated build. No game startup, mod loading, cache path changes or global
// driver settings. The command line only accepts these known engine names.
#[path = "../agility.rs"]
mod agility;
#[path = "../cpu_guard.rs"]
mod cpu_guard;

fn run(args: &[String]) -> Result<i32> {
    if args.len() == 1 && args[0] == "cpu" {
        return Ok(match cpu_guard::host_variant() { "znver5" => 15, "alderlake" => 14, _ => 13 });
    }
    if args.len() != 2 || !matches!(args[1].as_str(), "larp.exe" | "larp-znver5.exe" |
        "larp-cn.exe" | "larp-znver5-cn.exe" | "larp-alderlake.exe" | "larp-alderlake-cn.exe") {
        bail!("invalid target");
    }
    let target = &args[1];
    let size = match args[0].as_str() {
        "read" => 0, "1024" => 1024, "2048" => 2048, _ => bail!("invalid size"),
    };
    let drs = Drs::open()?;
    let current = effective_heap(&drs, target)?.0.unwrap_or(bytes_of(512)) >> 20;
    if size == 0 { return Ok(current as i32); }
    if current >= size { return Ok(0); }
    // A dedicated per-executable profile prevents touching an unrelated
    // application's driver profile. Never lower an already larger heap.
    let dedicated = format!("KaJn LMB ({target})");
    let profile = match drs.profile_for_exe(target)? {
        Some((handle, name)) if name == PROFILE || name == dedicated => handle,
        Some(_) => bail!("target already belongs to another profile"),
        None => {
            let handle = match drs.find_profile(&dedicated)? {
                Some(h) => h,
                None => drs.create_profile(&dedicated)?,
            };
            drs.add_app(handle, target)?;
            handle
        }
    };
    if drs.heap(profile)?.unwrap_or(0) < bytes_of(size) {
        drs.set_dword(profile, SHADER_HEAP_SETTING, bytes_of(size))?;
    }
    drs.save()?;
    Ok(0)
}

fn main() {
    std::process::exit(run(&std::env::args().skip(1).collect::<Vec<_>>()).unwrap_or(1));
}
