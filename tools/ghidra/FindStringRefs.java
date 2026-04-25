// Dumps references to one or more exact strings from the current Ghidra program.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript FindStringRefs.java "HoardingClicks" "BoundaryClicks"

import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Data;
import ghidra.program.model.listing.DataIterator;
import ghidra.program.model.listing.Function;
import ghidra.program.model.listing.Listing;
import ghidra.program.model.mem.Memory;
import ghidra.program.model.symbol.Reference;

public class FindStringRefs extends GhidraScript {
	@Override
	protected void run() throws Exception {
		String[] args = getScriptArgs();
		if (args.length == 0) {
			println("Usage: FindStringRefs.java <string> [<string> ...]");
			return;
		}

		println("String reference report for " + currentProgram.getName());
		println("");

		for (String target : Arrays.asList(args)) {
			Address addr = findStringAddress(target);
			println("TARGET: " + target);
			if (addr == null) {
				println("  <not found>");
				println("");
				continue;
			}

			println("  string @ " + addr);

			List<Reference> refs = new ArrayList<>();
			for (Reference ref : getReferencesTo(addr)) {
				refs.add(ref);
			}

			println("  refs: " + refs.size());
			if (refs.isEmpty()) {
				println("  <no references>");
			}
			else {
				for (Reference ref : refs) {
					Address from = ref.getFromAddress();
					Function fn = getFunctionContaining(from);
					String fnName = fn == null ? "<no function>" : fn.getName();
					String entry = fn == null ? "" : " entry=" + fn.getEntryPoint();
					println("  " + from + " " + ref.getReferenceType() + " -> " + fnName + entry);
				}
			}

			println("");
		}
	}

	private Address findStringAddress(String target) throws Exception {
		Data data = findDefinedStringData(target);
		if (data != null) {
			return data.getAddress();
		}

		Memory memory = currentProgram.getMemory();
		byte[] bytes = target.getBytes(StandardCharsets.US_ASCII);
		Address min = currentProgram.getMinAddress();
		Address found = memory.findBytes(min, bytes, null, true, monitor);
		if (found != null) {
			return found;
		}

		byte[] terminated = Arrays.copyOf(bytes, bytes.length + 1);
		return memory.findBytes(min, terminated, null, true, monitor);
	}

	private Data findDefinedStringData(String target) {
		Listing listing = currentProgram.getListing();
		DataIterator iter = listing.getDefinedData(true);
		while (iter.hasNext() && !monitor.isCancelled()) {
			Data data = iter.next();
			Object value = data.getValue();
			if (value == null) {
				continue;
			}

			if (target.equals(String.valueOf(value))) {
				return data;
			}
		}

		return null;
	}
}
