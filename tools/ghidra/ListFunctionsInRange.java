// Lists functions whose entrypoints fall within an address range.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript ListFunctionsInRange.java 00658000 00659fff

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;
import ghidra.program.model.symbol.Symbol;

public class ListFunctionsInRange extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length < 2) {
			println("Usage: ListFunctionsInRange.java <start_addr> <end_addr>");
			return;
		}

		Address start = toAddr(normalize(args[0]));
		Address end = toAddr(normalize(args[1]));
		if (start == null || end == null) {
			println("Invalid address range.");
			return;
		}

		Function fn = getFunctionAfter(start.previous());
		while (fn != null && fn.getEntryPoint().compareTo(end) <= 0) {
			Symbol sym = fn.getSymbol();
			String source = sym != null ? sym.getSource().toString() : "?";
			println(fn.getEntryPoint() + " " + fn.getName() + " source=" + source);
			fn = getFunctionAfter(fn.getEntryPoint());
		}
	}

	private static String normalize(String raw) {
		return raw.startsWith("0x") || raw.startsWith("0X") ? raw.substring(2) : raw;
	}
}
