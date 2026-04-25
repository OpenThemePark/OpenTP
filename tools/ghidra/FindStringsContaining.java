// Dumps defined strings whose text contains one or more substrings.
// Usage:
//   analyzeHeadless <projDir> <project> -process tp.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript FindStringsContaining.java "land" "hoard"

import java.util.Arrays;
import java.util.List;
import java.util.Locale;

import ghidra.app.script.GhidraScript;
import ghidra.program.model.listing.Data;
import ghidra.program.model.listing.DataIterator;
import ghidra.program.model.listing.Listing;

public class FindStringsContaining extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length == 0) {
			println("Usage: FindStringsContaining.java <substring> [<substring> ...]");
			return;
		}

		List<String> needles = Arrays.stream(args)
			.map(s -> s.toLowerCase(Locale.ROOT))
			.toList();

		println("Substring string report for " + currentProgram.getName());
		println("");

		Listing listing = currentProgram.getListing();
		DataIterator iter = listing.getDefinedData(true);
		while (iter.hasNext() && !monitor.isCancelled()) {
			Data data = iter.next();
			Object value = data.getValue();
			if (value == null) {
				continue;
			}

			String text = String.valueOf(value);
			String lowered = text.toLowerCase(Locale.ROOT);
			for (String needle : needles) {
				if (lowered.contains(needle)) {
					println(data.getAddress() + " len=" + data.getLength() + " " + text);
					break;
				}
			}
		}
	}
}
