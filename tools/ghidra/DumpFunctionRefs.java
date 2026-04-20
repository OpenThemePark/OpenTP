// Dumps callers and callees for one or more functions.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript DumpFunctionRefs.java 00659e20 00659300

import java.util.HashSet;
import java.util.Set;

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;
import ghidra.program.model.symbol.Reference;

public class DumpFunctionRefs extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length == 0) {
			println("Usage: DumpFunctionRefs.java <entry_addr> [<entry_addr> ...]");
			return;
		}

		for (String raw : args) {
			Address addr = toAddr(normalize(raw));
			Function fn = getFunctionAt(addr);
			if (fn == null) {
				fn = getFunctionContaining(addr);
			}
			if (fn == null) {
				println("ADDRESS " + raw + " <not a function>");
				continue;
			}
			println("FUNCTION " + fn.getName() + " entry=" + fn.getEntryPoint());
			println("CALLERS:");
			Reference[] refs = getReferencesTo(fn.getEntryPoint());
			Set<Address> seenCallers = new HashSet<>();
			for (Reference ref : refs) {
				Function caller = getFunctionContaining(ref.getFromAddress());
				if (caller == null) {
					continue;
				}
				if (seenCallers.add(caller.getEntryPoint())) {
					println("  " + caller.getName() + " entry=" + caller.getEntryPoint() + " via " + ref.getFromAddress());
				}
			}
			println("CALLEES:");
			Set<Function> callees = fn.getCalledFunctions(monitor);
			for (Function callee : callees) {
				println("  " + callee.getName() + " entry=" + callee.getEntryPoint());
			}
		}
	}

	private static String normalize(String raw) {
		return raw.startsWith("0x") || raw.startsWith("0X") ? raw.substring(2) : raw;
	}
}
