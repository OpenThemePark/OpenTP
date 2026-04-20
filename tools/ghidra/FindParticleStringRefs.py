# Dumps references to particle-related strings from the current Ghidra program.

from ghidra.program.model.symbol import RefType

TARGETS = [
    "Data\\Particle\\Tp2.plb",
    "Data\\Generic\\Weather\\raindrop.tga",
    "Data\\Generic\\Weather\\lightning.tga",
    "Data\\Generic\\Weather\\snow.tga",
    "CreateParticleEffect",
    "DestroyParticleEffect",
    "RepairParticleEffect",
    "UpgradeParticleEffect",
    "Particles: loaded %d bytes",
    "Particles: saved %d bytes",
    "GETCUSTPTCLCODE",
    "SPARK",
]


def iter_defined_strings():
    listing = currentProgram.getListing()
    data_iter = listing.getDefinedData(True)
    while data_iter.hasNext() and not monitor.isCancelled():
        data = data_iter.next()
        try:
            value = data.getValue()
        except:
            value = None
        if value is None:
            continue

        text = str(value)
        if not text:
            continue
        yield data, text


def format_ref(ref):
    from_addr = ref.getFromAddress()
    func = getFunctionContaining(from_addr)
    if func is None:
        func_name = "<no function>"
        entry = ""
    else:
        func_name = func.getName()
        entry = " entry=%s" % func.getEntryPoint()
    return "  %s %s -> %s%s" % (from_addr, ref.getReferenceType(), func_name, entry)


def main():
    found = {}
    for data, text in iter_defined_strings():
        if text in TARGETS:
            found[text] = data

    print("Particle string reference report for %s" % currentProgram.getName())
    print("")

    for target in TARGETS:
        data = found.get(target)
        if data is None:
            print("TARGET: %s" % target)
            print("  <not found as defined string>")
            print("")
            continue

        addr = data.getAddress()
        refs = list(getReferencesTo(addr))
        print("TARGET: %s" % target)
        print("  string @ %s" % addr)
        print("  refs: %d" % len(refs))
        if not refs:
            print("  <no references>")
        else:
            for ref in refs:
                print(format_ref(ref))
        print("")


if __name__ == "__main__":
    main()
