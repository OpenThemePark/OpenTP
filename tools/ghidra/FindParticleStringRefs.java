// Dumps references to particle-related strings from the current Ghidra program.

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

public class FindParticleStringRefs extends GhidraScript {

	public static final List<String> TARGETS = Arrays.asList(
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
		"Particles: loaded %d bytes",
		"Particles: saved %d bytes",
		"GETCUSTPTCLCODE",
		"SPARK"
	);

	@Override
	protected void run() throws Exception {
		println("Particle string reference report for " + currentProgram.getName());
		println("");

		for (String target : TARGETS) {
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

	public Address findStringAddress(String target) throws Exception {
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
