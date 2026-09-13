// Creates a missing function at an already-disassembled entry point and assigns
// a stable user-defined name.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript CreateFunction.java 00729530=Advisor_InitResponseDescriptors

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;
import ghidra.program.model.symbol.SourceType;

public class CreateFunction extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length == 0) {
			println("Usage: CreateFunction.java <entry_addr>=<name> [<entry_addr>=<name> ...]");
			return;
		}

		for (String arg : args) {
			int separator = arg.indexOf('=');
			if (separator <= 0 || separator == arg.length() - 1) {
				println("SKIP malformed arg: " + arg);
				continue;
			}

			String rawAddress = arg.substring(0, separator);
			String normalized = rawAddress.startsWith("0x") || rawAddress.startsWith("0X")
				? rawAddress.substring(2)
				: rawAddress;
			Address entry = toAddr(normalized);
			if (entry == null) {
				println("SKIP invalid address: " + rawAddress);
				continue;
			}

			Function function = getFunctionAt(entry);
			if (function == null) {
				if (getInstructionAt(entry) == null)
					disassemble(entry);
				function = createFunction(entry, null);
			}
			if (function == null) {
				println("SKIP function creation failed at: " + rawAddress);
				continue;
			}

			String name = arg.substring(separator + 1);
			function.setName(name, SourceType.USER_DEFINED);
			println("FUNCTION " + function.getEntryPoint() + " " + function.getName() +
				" body=" + function.getBody());
		}
	}
}
