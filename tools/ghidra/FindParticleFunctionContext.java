// Derives particle-related functions from string references in the current Ghidra program
// and prints caller/callee plus interesting data references for each recovered function.

import java.util.ArrayList;
import java.util.Arrays;
import java.nio.charset.StandardCharsets;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.Data;
import ghidra.program.model.listing.DataIterator;
import ghidra.program.model.listing.Function;
import ghidra.program.model.listing.Instruction;
import ghidra.program.model.listing.Listing;
import ghidra.program.model.mem.Memory;
import ghidra.program.model.symbol.Reference;

public class FindParticleFunctionContext extends GhidraScript {

	private static final List<String> TARGET_STRINGS = Arrays.asList(
		"Data\\Particle\\Tp2.plb",
		"Data\\Generic\\Weather\\raindrop.tga",
		"Data\\Generic\\Weather\\lightning.tga",
		"Data\\Generic\\Weather\\snow.tga",
		"Info.CreateParticleEffect",
		"Info.DestroyParticleEffect",
		"fountain.wad",
		"Create3",
		"Destroy3",
		"Create4",
		"CreateParticleEffect",
		"DestroyParticleEffect",
		"RepairParticleEffect",
		"UpgradeParticleEffect",
		"GETCUSTPTCLCODE",
		"SPARK"
	);

	@Override
	protected void run() throws Exception {
		Map<Function, Set<String>> originsByFunction = new LinkedHashMap<>();
		for (String target : TARGET_STRINGS) {
			Address stringAddr = findStringAddress(target);
			if (stringAddr == null) {
				continue;
			}

			for (Reference ref : getReferencesTo(stringAddr)) {
				Function fn = getFunctionContaining(ref.getFromAddress());
				if (fn == null) {
					continue;
				}

				originsByFunction.computeIfAbsent(fn, ignored -> new LinkedHashSet<>()).add(target);
			}
		}

		if (originsByFunction.isEmpty()) {
			println("No particle-related functions were recovered from string references.");
			return;
		}

		List<Function> functions = new ArrayList<>(originsByFunction.keySet());
		Collections.sort(functions, (left, right) -> left.getEntryPoint().compareTo(right.getEntryPoint()));

		for (Function fn : functions) {
			println("FUNCTION " + fn.getEntryPoint());
			println("  name: " + fn.getName());
			println("  entry: " + fn.getEntryPoint());
			println("  recovered from: " + String.join(", ", originsByFunction.get(fn)));
			printCallers(fn);
			printCallees(fn);
			printInterestingDataRefs(fn);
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

	private void printCallers(Function fn) {
		Set<String> callers = new LinkedHashSet<>();
		for (Reference ref : getReferencesTo(fn.getEntryPoint())) {
			Function caller = getFunctionContaining(ref.getFromAddress());
			if (caller != null && !caller.equals(fn)) {
				callers.add(caller.getName() + " entry=" + caller.getEntryPoint() + " via " + ref.getFromAddress());
			}
		}

		println("  callers: " + callers.size());
		for (String caller : callers) {
			println("    " + caller);
		}
	}

	private void printCallees(Function fn) {
		Set<String> callees = new LinkedHashSet<>();
		Instruction inst = getInstructionAt(fn.getEntryPoint());
		while (inst != null && fn.getBody().contains(inst.getAddress())) {
			for (Reference ref : inst.getReferencesFrom()) {
				if (!ref.getReferenceType().isCall()) {
					continue;
				}

				Function callee = getFunctionAt(ref.getToAddress());
				if (callee == null) {
					callee = getFunctionContaining(ref.getToAddress());
				}

				if (callee != null) {
					callees.add(callee.getName() + " entry=" + callee.getEntryPoint());
				}
				else {
					callees.add(ref.getToAddress().toString());
				}
			}

			inst = inst.getNext();
		}

		println("  callees: " + callees.size());
		for (String callee : callees) {
			println("    " + callee);
		}
	}

	private void printInterestingDataRefs(Function fn) {
		Set<String> refs = new LinkedHashSet<>();
		Instruction inst = getInstructionAt(fn.getEntryPoint());
		while (inst != null && fn.getBody().contains(inst.getAddress())) {
			for (Reference ref : inst.getReferencesFrom()) {
				if (!ref.getReferenceType().isData()) {
					continue;
				}

				Data data = getDataAt(ref.getToAddress());
				if (data == null || data.getValue() == null) {
					continue;
				}

				String text = String.valueOf(data.getValue());
				if (looksInteresting(text)) {
					refs.add(ref.getToAddress() + " = " + text);
				}
			}

			inst = inst.getNext();
		}

		println("  data/string refs: " + refs.size());
		for (String ref : refs) {
			println("    " + ref);
		}
	}

	private boolean looksInteresting(String text) {
		String lower = text.toLowerCase();
		for (String token : Arrays.asList("particle", "weather", "rain", "snow", "lightning", ".tga", ".plb")) {
			if (lower.contains(token)) {
				return true;
			}
		}
		return false;
	}
}
