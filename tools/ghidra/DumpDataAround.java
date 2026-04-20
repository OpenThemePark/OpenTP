// Dumps defined data and raw bytes around an address.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript DumpDataAround.java 009a3480 128

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Data;

public class DumpDataAround extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length < 1) {
			println("Usage: DumpDataAround.java <addr> [radius_bytes]");
			return;
		}

		Address center = toAddr(normalize(args[0]));
		int radius = args.length >= 2 ? Integer.parseInt(args[1]) : 96;
		if (center == null) {
			println("Invalid address.");
			return;
		}

		Address start = center.subtract(radius);
		Address end = center.add(radius);
		println("RANGE " + start + " .. " + end);

		Address cur = start;
		while (cur != null && cur.compareTo(end) <= 0) {
			Data data = getDataContaining(cur);
			if (data != null && data.getAddress().equals(cur)) {
				println("DATA " + data.getAddress() + " len=" + data.getLength() + " " + data);
			}

			StringBuilder sb = new StringBuilder();
			sb.append(cur).append(": ");
			for (int i = 0; i < 16 && cur.add(i).compareTo(end) <= 0; i++) {
				sb.append(String.format("%02x ", getByte(cur.add(i)) & 0xff));
			}
			println(sb.toString().trim());
			cur = cur.add(16);
		}
	}

	private static String normalize(String raw) {
		return raw.startsWith("0x") || raw.startsWith("0X") ? raw.substring(2) : raw;
	}
}
