# Wrapper lifetime — static observations only

[REA xrefs](evidence.json), Ghidra 12.1.4, `Game.exe` SHA256 `6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`. Each returned instruction address was checked with PE `objdump -Mintel -D`. The xref bundle contains addresses, not inferred call behavior.

- `00adf080`: 58 distinct sites, 57 loads into ECX and one address push (`00651c45`). This is not a no-writer claim: publication at `0089cae6` uses the address indirectly.
- `00adf088`: 38 distinct sites: 31 loads, four comparisons, one address push (`00652d7c` before `007cc960`), two direct stores (`00651c95`, ESI=1; `00651dd2`, zero). Indirect writes not ruled out.
- `00651db0` checks both `00adf07c` and `00adf088`. If both are nonzero it reloads the wrapper at `00651dc3` and calls slot zero at `00651dd0` with a stack-local output. Both bypasses and the normal return reach `00651dd2`, which clears **the gate**, not the wrapper global.
- With the previously established wrapper table `00948c60`, its slot zero is `0089c7d0`. On non-null ECX it invokes slot `+0xc` with 1 (`0089c7d8`); cell `00948c6c` selects `0089c8d0`. That calls `0089c790`, which loads wrapper+4, conditionally invokes the inner object's slot zero with 1 and clears wrapper+4 at `0089c7a6` on return. `0089c8e0` then calls `0086fece` with the wrapper on the bit-0 path. `0089c7df` zeroes the local result, not `00adf080`.

### Address-taking site: gate versus wrapper

PE check (`objdump -Mintel -D`, ranges `00652d70–00652d8c` and `007cc960–007cc98d`): the push at `00652d7c` passes **&00adf088**, not &00adf080. In callee-entry order the arguments to `007cc960` are a stack result pointer, the stream receiver, the gate address, length 4 and a null count pointer. At `007cc971` the stream slot `+0xc` receives the gate address and length. `007cc97c` is bypassed for the null count pointer; `007cc98a` writes the length-equality result to the stack output, not the gate. The helper does not establish a write to either global. The indirect callee's effects remain unverified; this address-taking site cannot establish wrapper replacement.

Thus reading the same global is not evidence that an earlier container or entry survives. No actual session, teardown frequency, full alias closure, or binding of `008a15f0` to a live instance is claimed.
