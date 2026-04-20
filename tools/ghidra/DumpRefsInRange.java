// Dumps references to all addresses in a given inclusive range.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript DumpRefsInRange.java 009a3400 009a3560

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Data;
import ghidra.program.model.listing.Function;
import ghidra.program.model.symbol.Reference;

public class DumpRefsInRange extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length < 2) {
			println("Usage: DumpRefsInRange.java <start_addr> <end_addr>");
			return;
		}

		Address start = toAddr(normalize(args[0]));
		Address end = toAddr(normalize(args[1]));
		if (start == null || end == null) {
			println("Invalid address range.");
			return;
		}

		Address cur = start;
		while (cur != null && cur.compareTo(end) <= 0) {
			Reference[] refs = getReferencesTo(cur);
			if (refs.length > 0) {
				Data data = getDataContaining(cur);
				String dataLabel = data != null ? data.toString() : "<no data>";
				println("TARGET " + cur + " " + dataLabel);
				for (Reference ref : refs) {
					Function f = getFunctionContaining(ref.getFromAddress());
					String fn = f != null ? f.getName() + " entry=" + f.getEntryPoint() : "<no function>";
					println("  " + ref.getFromAddress() + " " + ref.getReferenceType() + " -> " + fn);
				}
			}
			cur = cur.next();
		}
	}

	private static String normalize(String raw) {
		return raw.startsWith("0x") || raw.startsWith("0X") ? raw.substring(2) : raw;
	}
}
