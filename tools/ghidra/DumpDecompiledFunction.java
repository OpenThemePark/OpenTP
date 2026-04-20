// Dumps decompiled pseudocode for one or more function entry addresses.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript DumpDecompiledFunction.java 006a3150 006a2860

import java.util.Arrays;

import ghidra.app.decompiler.DecompInterface;
import ghidra.app.decompiler.DecompileOptions;
import ghidra.app.decompiler.DecompileResults;
import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;
import ghidra.program.model.listing.Listing;

public class DumpDecompiledFunction extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length == 0) {
			println("Usage: DumpDecompiledFunction.java <entry_addr> [<entry_addr> ...]");
			return;
		}

		DecompInterface decompiler = new DecompInterface();
		DecompileOptions options = new DecompileOptions();
		decompiler.setOptions(options);
		decompiler.toggleCCode(true);
		decompiler.toggleSyntaxTree(false);
		decompiler.setSimplificationStyle("decompile");
		if (!decompiler.openProgram(currentProgram)) {
			throw new IllegalStateException("Failed to open program in decompiler");
		}

		Listing listing = currentProgram.getListing();
		for (String rawArg : Arrays.asList(args)) {
			String normalized = rawArg.startsWith("0x") || rawArg.startsWith("0X") ? rawArg.substring(2) : rawArg;
			Address address = toAddr(normalized);
			if (address == null) {
				println("ADDRESS " + rawArg + " <invalid>");
				continue;
			}

			Function function = listing.getFunctionAt(address);
			if (function == null) {
				function = getFunctionContaining(address);
			}
			if (function == null) {
				println("ADDRESS " + rawArg + " <not a function>");
				continue;
			}

			println("FUNCTION " + function.getName() + " entry=" + function.getEntryPoint());
			DecompileResults results = decompiler.decompileFunction(function, 60, monitor);
			if (!results.decompileCompleted()) {
				println("DECOMPILE FAILED: " + results.getErrorMessage());
				continue;
			}

			String code = results.getDecompiledFunction().getC();
			println(code);
			println("END FUNCTION " + function.getName());
		}

		decompiler.dispose();
	}
}
