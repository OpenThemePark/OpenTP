// Dumps decoded instructions in an inclusive address range.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript DumpInstructions.java 005defd0 005df120

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Instruction;
import ghidra.program.model.listing.InstructionIterator;
import ghidra.program.model.listing.Listing;

public class DumpInstructions extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length < 2) {
			println("Usage: DumpInstructions.java <start_addr> <end_addr>");
			return;
		}

		Address start = toAddr(normalize(args[0]));
		Address end = toAddr(normalize(args[1]));
		if (start == null || end == null || start.compareTo(end) > 0) {
			println("Invalid address range.");
			return;
		}

		Listing listing = currentProgram.getListing();
		InstructionIterator instructions = listing.getInstructions(start, true);
		while (instructions.hasNext()) {
			Instruction instruction = instructions.next();
			if (instruction.getAddress().compareTo(end) > 0) {
				break;
			}
			println(instruction.getAddress() + "  " + instruction);
		}
	}

	private static String normalize(String raw) {
		return raw.startsWith("0x") || raw.startsWith("0X") ? raw.substring(2) : raw;
	}
}
