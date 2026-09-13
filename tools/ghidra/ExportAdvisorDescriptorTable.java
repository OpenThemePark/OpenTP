// Reconstructs the 665-entry advisor response descriptor table by emulating the
// straight-line static initializer at 00729530. The script deliberately accepts
// only the MOV/XOR/PUSH/POP/RET instruction set observed in Game.exe.
// Usage:
//   analyzeHeadless <projDir> <project> -process Game.exe -noanalysis \
//     -scriptPath <repo>/tools/ghidra \
//     -postScript ExportAdvisorDescriptorTable.java

import java.util.HashMap;
import java.util.Map;
import java.util.TreeMap;
import java.security.MessageDigest;

import ghidra.app.script.GhidraScript;
import ghidra.program.model.address.Address;
import ghidra.program.model.lang.Register;
import ghidra.program.model.listing.Instruction;
import ghidra.program.model.scalar.Scalar;

public class ExportAdvisorDescriptorTable extends GhidraScript {
	private static final long INITIALIZER = 0x00729530L;
	private static final long TABLE = 0x009de020L;
	private static final int STRIDE = 0x38;
	private static final int DWORDS_PER_DESCRIPTOR = STRIDE / 4;
	private static final int COUNT = 0x299;

	@Override
	protected void run() throws Exception {
		long[] values = new long[COUNT * DWORDS_PER_DESCRIPTOR];
		for (int i = 0; i < values.length; i++)
			values[i] = Integer.toUnsignedLong(getInt(toAddr(TABLE + i * 4L)));

		Map<String, Long> registers = new HashMap<>();
		Instruction instruction = getInstructionAt(toAddr(INITIALIZER));
		if (instruction == null)
			throw new IllegalStateException("Initializer 00729530 is not disassembled");

		int instructionCount = 0;
		int tableWrites = 0;
		while (instruction != null) {
			monitor.checkCancelled();
			instructionCount++;
			String mnemonic = instruction.getMnemonicString().toUpperCase();
			if ("MOV".equals(mnemonic)) {
				Long source = resolveValue(instruction.getOpObjects(1), registers);
				Object[] destination = instruction.getOpObjects(0);
				Register destinationRegister = first(destination, Register.class);
				if (destinationRegister != null) {
					if (source == null)
						throw unexpected(instruction, "unresolved MOV source");
					registers.put(destinationRegister.getName().toLowerCase(), source);
				}
				else {
					Address destinationAddress = first(destination, Address.class);
					if (destinationAddress == null)
						throw unexpected(instruction, "unresolved MOV destination");
					long offset = destinationAddress.getOffset() - TABLE;
					if (offset >= 0 && offset < (long)COUNT * STRIDE) {
						if ((offset & 3) != 0 || source == null)
							throw unexpected(instruction, "invalid descriptor write");
						values[(int)(offset / 4)] = source & 0xffffffffL;
						tableWrites++;
					}
				}
			}
			else if ("XOR".equals(mnemonic)) {
				Register destination = first(instruction.getOpObjects(0), Register.class);
				Register source = first(instruction.getOpObjects(1), Register.class);
				if (destination == null || source == null || !destination.equals(source))
					throw unexpected(instruction, "only XOR reg,reg is expected");
				registers.put(destination.getName().toLowerCase(), 0L);
			}
			else if ("PUSH".equals(mnemonic)) {
				// The initializer saves four incoming registers before overwriting them.
			}
			else if ("POP".equals(mnemonic)) {
				Register restored = first(instruction.getOpObjects(0), Register.class);
				if (restored != null)
					registers.remove(restored.getName().toLowerCase());
			}
			else if ("RET".equals(mnemonic)) {
				break;
			}
			else {
				throw unexpected(instruction, "unexpected instruction");
			}

			instruction = instruction.getNext();
		}

		String sha256 = sha256(values);
		println("ADVISOR_DESCRIPTOR_TABLE count=" + COUNT + " stride=0x38" +
			" initializer=00729530 instructions=" + instructionCount + " writes=" + tableWrites +
			" sha256=" + sha256);
		if (getScriptArgs().length > 0 && "summary".equalsIgnoreCase(getScriptArgs()[0])) {
			printDistribution("state", values, 0);
			printDistribution("type", values, 2);
			printDistribution("mode", values, 3);
			printDistribution("max_queued_dword", values, 8);
			printDistribution("value28", values, 10);
			printDistribution("value2c", values, 11);
			return;
		}
		println("index,address,state,response_id,type,mode,score_fn,value14,value18,value1c," +
			"max_queued,value24,value28,value2c,value30,resolved_unlock_index");
		for (int index = 0; index < COUNT; index++) {
			StringBuilder line = new StringBuilder();
			line.append(index).append(',').append(String.format("%08x", TABLE + (long)index * STRIDE));
			for (int field = 0; field < DWORDS_PER_DESCRIPTOR; field++)
				line.append(',').append(String.format("%08x", values[index * DWORDS_PER_DESCRIPTOR + field]));
			println(line.toString());
		}
	}

	private void printDistribution(String name, long[] values, int field) {
		Map<Long, Integer> counts = new TreeMap<>();
		for (int index = 0; index < COUNT; index++) {
			long value = values[index * DWORDS_PER_DESCRIPTOR + field];
			counts.put(value, counts.getOrDefault(value, 0) + 1);
		}
		StringBuilder line = new StringBuilder("DISTRIBUTION ").append(name);
		for (Map.Entry<Long, Integer> entry : counts.entrySet())
			line.append(' ').append(String.format("%08x", entry.getKey())).append(':').append(entry.getValue());
		println(line.toString());
	}

	private static String sha256(long[] values) throws Exception {
		MessageDigest digest = MessageDigest.getInstance("SHA-256");
		for (long value : values) {
			for (int shift = 0; shift < 32; shift += 8)
				digest.update((byte)(value >>> shift));
		}
		StringBuilder result = new StringBuilder();
		for (byte value : digest.digest())
			result.append(String.format("%02x", value & 0xff));
		return result.toString();
	}

	private static Long resolveValue(Object[] objects, Map<String, Long> registers) {
		Register register = first(objects, Register.class);
		if (register != null)
			return registers.get(register.getName().toLowerCase());
		Scalar scalar = first(objects, Scalar.class);
		if (scalar != null)
			return scalar.getUnsignedValue();
		Address address = first(objects, Address.class);
		return address == null ? null : address.getOffset();
	}

	private static <T> T first(Object[] objects, Class<T> type) {
		for (Object object : objects) {
			if (type.isInstance(object))
				return type.cast(object);
		}
		return null;
	}

	private static IllegalStateException unexpected(Instruction instruction, String reason) {
		return new IllegalStateException(reason + " at " + instruction.getAddress() + ": " + instruction);
	}
}
