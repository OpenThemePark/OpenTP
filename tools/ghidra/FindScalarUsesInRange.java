// Finds instruction operands whose scalar values fall within a target range.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript FindScalarUsesInRange.java 009a3000 009a3600

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Function;
import ghidra.program.model.listing.Instruction;
import ghidra.program.model.scalar.Scalar;

public class FindScalarUsesInRange extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length < 2) {
			println("Usage: FindScalarUsesInRange.java <start_addr> <end_addr>");
			return;
		}

		long start = parseHexValue(args[0]);
		long end = parseHexValue(args[1]);
		for (Instruction ins = getFirstInstruction(); ins != null; ins = ins.getNext()) {
			for (int opIndex = 0; opIndex < ins.getNumOperands(); opIndex++) {
				Object[] objs = ins.getOpObjects(opIndex);
				for (Object obj : objs) {
					if (obj instanceof Scalar scalar) {
						long value = scalar.getUnsignedValue();
						if (Long.compareUnsigned(value, start) >= 0 &&
							Long.compareUnsigned(value, end) <= 0) {
							Function fn = getFunctionContaining(ins.getAddress());
							String fnName = fn != null ? fn.getName() + " entry=" + fn.getEntryPoint() : "<no function>";
							println(ins.getAddress() + " " + ins + " scalar=" + String.format("%08x", value) + " -> " + fnName);
						}
					}
				}
			}
		}
	}

	private long parseHexValue(String raw) {
		String normalized = raw.startsWith("0x") || raw.startsWith("0X") ? raw.substring(2) : raw;
		return Long.parseUnsignedLong(normalized, 16);
	}
}
