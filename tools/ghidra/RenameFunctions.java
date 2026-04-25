// Renames one or more functions by entry address.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript RenameFunctions.java 00508d40=UI_PrimitivePreloadFromHere2000 00459520=Config_InitDefaults

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;
import ghidra.program.model.symbol.SourceType;

public class RenameFunctions extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length == 0) {
			println("Usage: RenameFunctions.java <entry_addr>=<new_name> [<entry_addr>=<new_name> ...]");
			return;
		}

		for (String arg : args) {
			int separator = arg.indexOf('=');
			if (separator <= 0 || separator == arg.length() - 1) {
				println("SKIP malformed arg: " + arg);
				continue;
			}

			String rawAddress = arg.substring(0, separator);
			String newName = arg.substring(separator + 1);
			String normalized = rawAddress.startsWith("0x") || rawAddress.startsWith("0X")
				? rawAddress.substring(2)
				: rawAddress;
			Address address = toAddr(normalized);
			if (address == null) {
				println("SKIP invalid address: " + rawAddress);
				continue;
			}

			Function function = getFunctionAt(address);
			if (function == null) {
				function = getFunctionContaining(address);
			}
			if (function == null) {
				println("SKIP no function at: " + rawAddress);
				continue;
			}

			String oldName = function.getName();
			function.setName(newName, SourceType.USER_DEFINED);
			println("RENAMED " + function.getEntryPoint() + " " + oldName + " -> " + newName);
		}
	}
}
