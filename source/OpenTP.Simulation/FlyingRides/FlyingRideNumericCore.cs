namespace OpenTP.Simulation.FlyingRides;

/// <summary>
/// Proven numerical boundaries of Game.exe:006b25f0. See flyingride-rea-numeric.md.
/// Models returned integer values, not the x87 status/control register or traps.
/// Requires masked exceptions and 53/64-bit precision, as captured by the oracle.
/// </summary>
public static class FlyingRideNumericCore
{
    /// <summary>
    /// Read one original 006b1ea0-initialized table cell. Callers apply the native
    /// &amp; 0xfff mask themselves. Managed bounds checks replace invalid native reads.
    /// </summary>
    public static int ReadSineTable(int index)
    {
        if ((uint)index >= 4096u) throw new ArgumentOutOfRangeException(nameof(index));
        return System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(SineBytes.AsSpan(index * 4, 4));
    }

    // 4096 signed DWORDs captured from ORIGINAL initializer instructions,
    // independently equal on native AMD x87 PC53/PC64 and Unicorn 2.1.4.
    // Byte SHA256: 766be94d53dc4cd13974c2eb10c8119ad61b6947a9c78597cf7e56c8680e02dd
    private static readonly byte[] SineBytes = Convert.FromBase64String(
        // BEGIN ORIGINAL SINE TABLE
        "AAAAAAIAAAADAAAABQAAAAYAAAAIAAAACQAAAAsAAAANAAAADgAAABAAAAARAAAAEwAAABQAAAAWAAAAGAAAABkAAAAbAAAAHAAAAB4AAAAfAAAA" +
        "IQAAACMAAAAkAAAAJgAAACcAAAApAAAAKgAAACwAAAAuAAAALwAAADEAAAAyAAAANAAAADUAAAA3AAAAOQAAADoAAAA8AAAAPQAAAD8AAABAAAAA" +
        "QgAAAEMAAABFAAAARwAAAEgAAABKAAAASwAAAE0AAABOAAAAUAAAAFIAAABTAAAAVQAAAFYAAABYAAAAWQAAAFsAAABdAAAAXgAAAGAAAABhAAAA" +
        "YwAAAGQAAABmAAAAZwAAAGkAAABrAAAAbAAAAG4AAABvAAAAcQAAAHIAAAB0AAAAdgAAAHcAAAB5AAAAegAAAHwAAAB9AAAAfwAAAIAAAACCAAAA" +
        "hAAAAIUAAACHAAAAiAAAAIoAAACLAAAAjQAAAI4AAACQAAAAkgAAAJMAAACVAAAAlgAAAJgAAACZAAAAmwAAAJwAAACeAAAAoAAAAKEAAACjAAAA" +
        "pAAAAKYAAACnAAAAqQAAAKoAAACsAAAArgAAAK8AAACxAAAAsgAAALQAAAC1AAAAtwAAALgAAAC6AAAAuwAAAL0AAAC/AAAAwAAAAMIAAADDAAAA" +
        "xQAAAMYAAADIAAAAyQAAAMsAAADMAAAAzgAAAM8AAADRAAAA0wAAANQAAADWAAAA1wAAANkAAADaAAAA3AAAAN0AAADfAAAA4AAAAOIAAADjAAAA" +
        "5QAAAOYAAADoAAAA6gAAAOsAAADtAAAA7gAAAPAAAADxAAAA8wAAAPQAAAD2AAAA9wAAAPkAAAD6AAAA/AAAAP0AAAD/AAAAAAEAAAIBAAADAQAA" +
        "BQEAAAcBAAAIAQAACgEAAAsBAAANAQAADgEAABABAAARAQAAEwEAABQBAAAWAQAAFwEAABkBAAAaAQAAHAEAAB0BAAAfAQAAIAEAACIBAAAjAQAA" +
        "JQEAACYBAAAoAQAAKQEAACsBAAAsAQAALgEAAC8BAAAxAQAAMgEAADQBAAA1AQAANwEAADgBAAA6AQAAOwEAAD0BAAA+AQAAQAEAAEEBAABDAQAA" +
        "RAEAAEYBAABHAQAASQEAAEoBAABMAQAATQEAAE8BAABQAQAAUgEAAFMBAABVAQAAVgEAAFcBAABZAQAAWgEAAFwBAABdAQAAXwEAAGABAABiAQAA" +
        "YwEAAGUBAABmAQAAaAEAAGkBAABrAQAAbAEAAG4BAABvAQAAcQEAAHIBAABzAQAAdQEAAHYBAAB4AQAAeQEAAHsBAAB8AQAAfgEAAH8BAACBAQAA" +
        "ggEAAIQBAACFAQAAhgEAAIgBAACJAQAAiwEAAIwBAACOAQAAjwEAAJEBAACSAQAAkwEAAJUBAACWAQAAmAEAAJkBAACbAQAAnAEAAJ4BAACfAQAA" +
        "oAEAAKIBAACjAQAApQEAAKYBAACoAQAAqQEAAKoBAACsAQAArQEAAK8BAACwAQAAsgEAALMBAAC0AQAAtgEAALcBAAC5AQAAugEAALsBAAC9AQAA" +
        "vgEAAMABAADBAQAAwwEAAMQBAADFAQAAxwEAAMgBAADKAQAAywEAAMwBAADOAQAAzwEAANEBAADSAQAA0wEAANUBAADWAQAA2AEAANkBAADaAQAA" +
        "3AEAAN0BAADfAQAA4AEAAOEBAADjAQAA5AEAAOUBAADnAQAA6AEAAOoBAADrAQAA7AEAAO4BAADvAQAA8QEAAPIBAADzAQAA9QEAAPYBAAD3AQAA" +
        "+QEAAPoBAAD7AQAA/QEAAP4BAAAAAgAAAQIAAAICAAAEAgAABQIAAAYCAAAIAgAACQIAAAoCAAAMAgAADQIAAA4CAAAQAgAAEQIAABICAAAUAgAA" +
        "FQIAABcCAAAYAgAAGQIAABsCAAAcAgAAHQIAAB8CAAAgAgAAIQIAACMCAAAkAgAAJQIAACYCAAAoAgAAKQIAACoCAAAsAgAALQIAAC4CAAAwAgAA" +
        "MQIAADICAAA0AgAANQIAADYCAAA4AgAAOQIAADoCAAA8AgAAPQIAAD4CAAA/AgAAQQIAAEICAABDAgAARQIAAEYCAABHAgAASAIAAEoCAABLAgAA" +
        "TAIAAE4CAABPAgAAUAIAAFECAABTAgAAVAIAAFUCAABXAgAAWAIAAFkCAABaAgAAXAIAAF0CAABeAgAAXwIAAGECAABiAgAAYwIAAGUCAABmAgAA" +
        "ZwIAAGgCAABqAgAAawIAAGwCAABtAgAAbwIAAHACAABxAgAAcgIAAHQCAAB1AgAAdgIAAHcCAAB4AgAAegIAAHsCAAB8AgAAfQIAAH8CAACAAgAA" +
        "gQIAAIICAACEAgAAhQIAAIYCAACHAgAAiAIAAIoCAACLAgAAjAIAAI0CAACOAgAAkAIAAJECAACSAgAAkwIAAJQCAACWAgAAlwIAAJgCAACZAgAA" +
        "mgIAAJwCAACdAgAAngIAAJ8CAACgAgAAogIAAKMCAACkAgAApQIAAKYCAACnAgAAqQIAAKoCAACrAgAArAIAAK0CAACvAgAAsAIAALECAACyAgAA" +
        "swIAALQCAAC1AgAAtwIAALgCAAC5AgAAugIAALsCAAC8AgAAvgIAAL8CAADAAgAAwQIAAMICAADDAgAAxAIAAMUCAADHAgAAyAIAAMkCAADKAgAA" +
        "ywIAAMwCAADNAgAAzwIAANACAADRAgAA0gIAANMCAADUAgAA1QIAANYCAADXAgAA2QIAANoCAADbAgAA3AIAAN0CAADeAgAA3wIAAOACAADhAgAA" +
        "4gIAAOMCAADlAgAA5gIAAOcCAADoAgAA6QIAAOoCAADrAgAA7AIAAO0CAADuAgAA7wIAAPACAADxAgAA8gIAAPQCAAD1AgAA9gIAAPcCAAD4AgAA" +
        "+QIAAPoCAAD7AgAA/AIAAP0CAAD+AgAA/wIAAAADAAABAwAAAgMAAAMDAAAEAwAABQMAAAYDAAAHAwAACAMAAAkDAAAKAwAACwMAAAwDAAAOAwAA" +
        "DwMAABADAAARAwAAEgMAABMDAAAUAwAAFQMAABYDAAAXAwAAGAMAABkDAAAaAwAAGwMAABwDAAAdAwAAHgMAAB4DAAAfAwAAIAMAACEDAAAiAwAA" +
        "IwMAACQDAAAlAwAAJgMAACcDAAAoAwAAKQMAACoDAAArAwAALAMAAC0DAAAuAwAALwMAADADAAAxAwAAMgMAADMDAAA0AwAANQMAADYDAAA2AwAA" +
        "NwMAADgDAAA5AwAAOgMAADsDAAA8AwAAPQMAAD4DAAA/AwAAQAMAAEEDAABCAwAAQgMAAEMDAABEAwAARQMAAEYDAABHAwAASAMAAEkDAABKAwAA" +
        "SwMAAEsDAABMAwAATQMAAE4DAABPAwAAUAMAAFEDAABSAwAAUwMAAFMDAABUAwAAVQMAAFYDAABXAwAAWAMAAFkDAABZAwAAWgMAAFsDAABcAwAA" +
        "XQMAAF4DAABfAwAAXwMAAGADAABhAwAAYgMAAGMDAABkAwAAZAMAAGUDAABmAwAAZwMAAGgDAABpAwAAaQMAAGoDAABrAwAAbAMAAG0DAABuAwAA" +
        "bgMAAG8DAABwAwAAcQMAAHIDAAByAwAAcwMAAHQDAAB1AwAAdQMAAHYDAAB3AwAAeAMAAHkDAAB5AwAAegMAAHsDAAB8AwAAfQMAAH0DAAB+AwAA" +
        "fwMAAIADAACAAwAAgQMAAIIDAACDAwAAgwMAAIQDAACFAwAAhgMAAIYDAACHAwAAiAMAAIkDAACJAwAAigMAAIsDAACLAwAAjAMAAI0DAACOAwAA" +
        "jgMAAI8DAACQAwAAkQMAAJEDAACSAwAAkwMAAJMDAACUAwAAlQMAAJUDAACWAwAAlwMAAJgDAACYAwAAmQMAAJoDAACaAwAAmwMAAJwDAACcAwAA" +
        "nQMAAJ4DAACeAwAAnwMAAKADAACgAwAAoQMAAKIDAACiAwAAowMAAKQDAACkAwAApQMAAKYDAACmAwAApwMAAKgDAACoAwAAqQMAAKkDAACqAwAA" +
        "qwMAAKsDAACsAwAArQMAAK0DAACuAwAArgMAAK8DAACwAwAAsAMAALEDAACxAwAAsgMAALMDAACzAwAAtAMAALQDAAC1AwAAtgMAALYDAAC3AwAA" +
        "twMAALgDAAC5AwAAuQMAALoDAAC6AwAAuwMAALsDAAC8AwAAvQMAAL0DAAC+AwAAvgMAAL8DAAC/AwAAwAMAAMADAADBAwAAwQMAAMIDAADDAwAA" +
        "wwMAAMQDAADEAwAAxQMAAMUDAADGAwAAxgMAAMcDAADHAwAAyAMAAMgDAADJAwAAyQMAAMoDAADKAwAAywMAAMsDAADMAwAAzAMAAM0DAADNAwAA" +
        "zgMAAM4DAADPAwAAzwMAANADAADQAwAA0QMAANEDAADSAwAA0gMAANMDAADTAwAA0wMAANQDAADUAwAA1QMAANUDAADWAwAA1gMAANcDAADXAwAA" +
        "1wMAANgDAADYAwAA2QMAANkDAADaAwAA2gMAANoDAADbAwAA2wMAANwDAADcAwAA3QMAAN0DAADdAwAA3gMAAN4DAADfAwAA3wMAAN8DAADgAwAA" +
        "4AMAAOEDAADhAwAA4QMAAOIDAADiAwAA4gMAAOMDAADjAwAA5AMAAOQDAADkAwAA5QMAAOUDAADlAwAA5gMAAOYDAADmAwAA5wMAAOcDAADnAwAA" +
        "6AMAAOgDAADoAwAA6QMAAOkDAADpAwAA6gMAAOoDAADqAwAA6wMAAOsDAADrAwAA7AMAAOwDAADsAwAA7QMAAO0DAADtAwAA7gMAAO4DAADuAwAA" +
        "7gMAAO8DAADvAwAA7wMAAPADAADwAwAA8AMAAPADAADxAwAA8QMAAPEDAADxAwAA8gMAAPIDAADyAwAA8gMAAPMDAADzAwAA8wMAAPMDAAD0AwAA" +
        "9AMAAPQDAAD0AwAA9QMAAPUDAAD1AwAA9QMAAPYDAAD2AwAA9gMAAPYDAAD2AwAA9wMAAPcDAAD3AwAA9wMAAPgDAAD4AwAA+AMAAPgDAAD4AwAA" +
        "+AMAAPkDAAD5AwAA+QMAAPkDAAD5AwAA+gMAAPoDAAD6AwAA+gMAAPoDAAD6AwAA+wMAAPsDAAD7AwAA+wMAAPsDAAD7AwAA/AMAAPwDAAD8AwAA" +
        "/AMAAPwDAAD8AwAA/AMAAPwDAAD9AwAA/QMAAP0DAAD9AwAA/QMAAP0DAAD9AwAA/QMAAP4DAAD+AwAA/gMAAP4DAAD+AwAA/gMAAP4DAAD+AwAA" +
        "/gMAAP4DAAD/AwAA/wMAAP8DAAD/AwAA/wMAAP8DAAD/AwAA/wMAAP8DAAD/AwAA/wMAAP8DAAD/AwAA/wMAAP8DAAAABAAAAAQAAAAEAAAABAAA" +
        "AAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAA" +
        "AAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAP8DAAD/AwAA/wMAAP8DAAD/AwAA" +
        "/wMAAP8DAAD/AwAA/wMAAP8DAAD/AwAA/wMAAP8DAAD/AwAA/wMAAP4DAAD+AwAA/gMAAP4DAAD+AwAA/gMAAP4DAAD+AwAA/gMAAP4DAAD9AwAA" +
        "/QMAAP0DAAD9AwAA/QMAAP0DAAD9AwAA/QMAAPwDAAD8AwAA/AMAAPwDAAD8AwAA/AMAAPwDAAD8AwAA+wMAAPsDAAD7AwAA+wMAAPsDAAD7AwAA" +
        "+gMAAPoDAAD6AwAA+gMAAPoDAAD6AwAA+QMAAPkDAAD5AwAA+QMAAPkDAAD4AwAA+AMAAPgDAAD4AwAA+AMAAPgDAAD3AwAA9wMAAPcDAAD3AwAA" +
        "9gMAAPYDAAD2AwAA9gMAAPYDAAD1AwAA9QMAAPUDAAD1AwAA9AMAAPQDAAD0AwAA9AMAAPMDAADzAwAA8wMAAPMDAADyAwAA8gMAAPIDAADyAwAA" +
        "8QMAAPEDAADxAwAA8QMAAPADAADwAwAA8AMAAPADAADvAwAA7wMAAO8DAADuAwAA7gMAAO4DAADuAwAA7QMAAO0DAADtAwAA7AMAAOwDAADsAwAA" +
        "6wMAAOsDAADrAwAA6gMAAOoDAADqAwAA6QMAAOkDAADpAwAA6AMAAOgDAADoAwAA5wMAAOcDAADnAwAA5gMAAOYDAADmAwAA5QMAAOUDAADlAwAA" +
        "5AMAAOQDAADkAwAA4wMAAOMDAADiAwAA4gMAAOIDAADhAwAA4QMAAOEDAADgAwAA4AMAAN8DAADfAwAA3wMAAN4DAADeAwAA3QMAAN0DAADdAwAA" +
        "3AMAANwDAADbAwAA2wMAANoDAADaAwAA2gMAANkDAADZAwAA2AMAANgDAADXAwAA1wMAANcDAADWAwAA1gMAANUDAADVAwAA1AMAANQDAADTAwAA" +
        "0wMAANMDAADSAwAA0gMAANEDAADRAwAA0AMAANADAADPAwAAzwMAAM4DAADOAwAAzQMAAM0DAADMAwAAzAMAAMsDAADLAwAAygMAAMoDAADJAwAA" +
        "yQMAAMgDAADIAwAAxwMAAMcDAADGAwAAxgMAAMUDAADFAwAAxAMAAMQDAADDAwAAwwMAAMIDAADBAwAAwQMAAMADAADAAwAAvwMAAL8DAAC+AwAA" +
        "vgMAAL0DAAC9AwAAvAMAALsDAAC7AwAAugMAALoDAAC5AwAAuQMAALgDAAC3AwAAtwMAALYDAAC2AwAAtQMAALQDAAC0AwAAswMAALMDAACyAwAA" +
        "sQMAALEDAACwAwAAsAMAAK8DAACuAwAArgMAAK0DAACtAwAArAMAAKsDAACrAwAAqgMAAKkDAACpAwAAqAMAAKgDAACnAwAApgMAAKYDAAClAwAA" +
        "pAMAAKQDAACjAwAAogMAAKIDAAChAwAAoAMAAKADAACfAwAAngMAAJ4DAACdAwAAnAMAAJwDAACbAwAAmgMAAJoDAACZAwAAmAMAAJgDAACXAwAA" +
        "lgMAAJUDAACVAwAAlAMAAJMDAACTAwAAkgMAAJEDAACRAwAAkAMAAI8DAACOAwAAjgMAAI0DAACMAwAAiwMAAIsDAACKAwAAiQMAAIkDAACIAwAA" +
        "hwMAAIYDAACGAwAAhQMAAIQDAACDAwAAgwMAAIIDAACBAwAAgAMAAIADAAB/AwAAfgMAAH0DAAB9AwAAfAMAAHsDAAB6AwAAeQMAAHkDAAB4AwAA" +
        "dwMAAHYDAAB1AwAAdQMAAHQDAABzAwAAcgMAAHIDAABxAwAAcAMAAG8DAABuAwAAbgMAAG0DAABsAwAAawMAAGoDAABpAwAAaQMAAGgDAABnAwAA" +
        "ZgMAAGUDAABkAwAAZAMAAGMDAABiAwAAYQMAAGADAABfAwAAXwMAAF4DAABdAwAAXAMAAFsDAABaAwAAWQMAAFkDAABYAwAAVwMAAFYDAABVAwAA" +
        "VAMAAFMDAABTAwAAUgMAAFEDAABQAwAATwMAAE4DAABNAwAATAMAAEsDAABLAwAASgMAAEkDAABIAwAARwMAAEYDAABFAwAARAMAAEMDAABCAwAA" +
        "QgMAAEEDAABAAwAAPwMAAD4DAAA9AwAAPAMAADsDAAA6AwAAOQMAADgDAAA3AwAANgMAADYDAAA1AwAANAMAADMDAAAyAwAAMQMAADADAAAvAwAA" +
        "LgMAAC0DAAAsAwAAKwMAACoDAAApAwAAKAMAACcDAAAmAwAAJQMAACQDAAAjAwAAIgMAACEDAAAgAwAAHwMAAB4DAAAeAwAAHQMAABwDAAAbAwAA" +
        "GgMAABkDAAAYAwAAFwMAABYDAAAVAwAAFAMAABMDAAASAwAAEQMAABADAAAPAwAADgMAAAwDAAALAwAACgMAAAkDAAAIAwAABwMAAAYDAAAFAwAA" +
        "BAMAAAMDAAACAwAAAQMAAAADAAD/AgAA/gIAAP0CAAD8AgAA+wIAAPoCAAD5AgAA+AIAAPcCAAD2AgAA9QIAAPQCAADzAgAA8QIAAPACAADvAgAA" +
        "7gIAAO0CAADsAgAA6wIAAOoCAADpAgAA6AIAAOcCAADmAgAA5QIAAOMCAADiAgAA4QIAAOACAADfAgAA3gIAAN0CAADcAgAA2wIAANoCAADZAgAA" +
        "1wIAANYCAADVAgAA1AIAANMCAADSAgAA0QIAANACAADPAgAAzQIAAMwCAADLAgAAygIAAMkCAADIAgAAxwIAAMUCAADEAgAAwwIAAMICAADBAgAA" +
        "wAIAAL8CAAC+AgAAvAIAALsCAAC6AgAAuQIAALgCAAC3AgAAtQIAALQCAACzAgAAsgIAALECAACwAgAArwIAAK0CAACsAgAAqwIAAKoCAACpAgAA" +
        "pwIAAKYCAAClAgAApAIAAKMCAACiAgAAoAIAAJ8CAACeAgAAnQIAAJwCAACaAgAAmQIAAJgCAACXAgAAlgIAAJQCAACTAgAAkgIAAJECAACQAgAA" +
        "jgIAAI0CAACMAgAAiwIAAIoCAACIAgAAhwIAAIYCAACFAgAAhAIAAIICAACBAgAAgAIAAH8CAAB9AgAAfAIAAHsCAAB6AgAAeAIAAHcCAAB2AgAA" +
        "dQIAAHQCAAByAgAAcQIAAHACAABvAgAAbQIAAGwCAABrAgAAagIAAGgCAABnAgAAZgIAAGUCAABjAgAAYgIAAGECAABfAgAAXgIAAF0CAABcAgAA" +
        "WgIAAFkCAABYAgAAVwIAAFUCAABUAgAAUwIAAFECAABQAgAATwIAAE4CAABMAgAASwIAAEoCAABIAgAARwIAAEYCAABFAgAAQwIAAEICAABBAgAA" +
        "PwIAAD4CAAA9AgAAPAIAADoCAAA5AgAAOAIAADYCAAA1AgAANAIAADICAAAxAgAAMAIAAC4CAAAtAgAALAIAACoCAAApAgAAKAIAACYCAAAlAgAA" +
        "JAIAACMCAAAhAgAAIAIAAB8CAAAdAgAAHAIAABsCAAAZAgAAGAIAABcCAAAVAgAAFAIAABICAAARAgAAEAIAAA4CAAANAgAADAIAAAoCAAAJAgAA" +
        "CAIAAAYCAAAFAgAABAIAAAICAAABAgAAAAIAAP4BAAD9AQAA+wEAAPoBAAD5AQAA9wEAAPYBAAD1AQAA8wEAAPIBAADxAQAA7wEAAO4BAADsAQAA" +
        "6wEAAOoBAADoAQAA5wEAAOUBAADkAQAA4wEAAOEBAADgAQAA3wEAAN0BAADcAQAA2gEAANkBAADYAQAA1gEAANUBAADTAQAA0gEAANEBAADPAQAA" +
        "zgEAAMwBAADLAQAAygEAAMgBAADHAQAAxQEAAMQBAADDAQAAwQEAAMABAAC+AQAAvQEAALsBAAC6AQAAuQEAALcBAAC2AQAAtAEAALMBAACyAQAA" +
        "sAEAAK8BAACtAQAArAEAAKoBAACpAQAAqAEAAKYBAAClAQAAowEAAKIBAACgAQAAnwEAAJ4BAACcAQAAmwEAAJkBAACYAQAAlgEAAJUBAACTAQAA" +
        "kgEAAJEBAACPAQAAjgEAAIwBAACLAQAAiQEAAIgBAACGAQAAhQEAAIQBAACCAQAAgQEAAH8BAAB+AQAAfAEAAHsBAAB5AQAAeAEAAHYBAAB1AQAA" +
        "cwEAAHIBAABxAQAAbwEAAG4BAABsAQAAawEAAGkBAABoAQAAZgEAAGUBAABjAQAAYgEAAGABAABfAQAAXQEAAFwBAABaAQAAWQEAAFcBAABWAQAA" +
        "VQEAAFMBAABSAQAAUAEAAE8BAABNAQAATAEAAEoBAABJAQAARwEAAEYBAABEAQAAQwEAAEEBAABAAQAAPgEAAD0BAAA7AQAAOgEAADgBAAA3AQAA" +
        "NQEAADQBAAAyAQAAMQEAAC8BAAAuAQAALAEAACsBAAApAQAAKAEAACYBAAAlAQAAIwEAACIBAAAgAQAAHwEAAB0BAAAcAQAAGgEAABkBAAAXAQAA" +
        "FgEAABQBAAATAQAAEQEAABABAAAOAQAADQEAAAsBAAAKAQAACAEAAAcBAAAFAQAAAwEAAAIBAAAAAQAA/wAAAP0AAAD8AAAA+gAAAPkAAAD3AAAA" +
        "9gAAAPQAAADzAAAA8QAAAPAAAADuAAAA7QAAAOsAAADqAAAA6AAAAOYAAADlAAAA4wAAAOIAAADgAAAA3wAAAN0AAADcAAAA2gAAANkAAADXAAAA" +
        "1gAAANQAAADTAAAA0QAAAM8AAADOAAAAzAAAAMsAAADJAAAAyAAAAMYAAADFAAAAwwAAAMIAAADAAAAAvwAAAL0AAAC7AAAAugAAALgAAAC3AAAA" +
        "tQAAALQAAACyAAAAsQAAAK8AAACuAAAArAAAAKoAAACpAAAApwAAAKYAAACkAAAAowAAAKEAAACgAAAAngAAAJwAAACbAAAAmQAAAJgAAACWAAAA" +
        "lQAAAJMAAACSAAAAkAAAAI4AAACNAAAAiwAAAIoAAACIAAAAhwAAAIUAAACEAAAAggAAAIAAAAB/AAAAfQAAAHwAAAB6AAAAeQAAAHcAAAB2AAAA" +
        "dAAAAHIAAABxAAAAbwAAAG4AAABsAAAAawAAAGkAAABnAAAAZgAAAGQAAABjAAAAYQAAAGAAAABeAAAAXQAAAFsAAABZAAAAWAAAAFYAAABVAAAA" +
        "UwAAAFIAAABQAAAATgAAAE0AAABLAAAASgAAAEgAAABHAAAARQAAAEMAAABCAAAAQAAAAD8AAAA9AAAAPAAAADoAAAA5AAAANwAAADUAAAA0AAAA" +
        "MgAAADEAAAAvAAAALgAAACwAAAAqAAAAKQAAACcAAAAmAAAAJAAAACMAAAAhAAAAHwAAAB4AAAAcAAAAGwAAABkAAAAYAAAAFgAAABQAAAATAAAA" +
        "EQAAABAAAAAOAAAADQAAAAsAAAAJAAAACAAAAAYAAAAFAAAAAwAAAAIAAAAAAAAA//////7////8////+/////n////4////9v////T////z////" +
        "8f////D////u////7f///+v////p////6P///+b////l////4////+L////g////3v///93////b////2v///9j////X////1f///9P////S////" +
        "0P///8/////N////zP///8r////I////x////8X////E////wv///8H///+/////vv///7z///+6////uf///7f///+2////tP///7P///+x////" +
        "r////67///+s////q////6n///+o////pv///6T///+j////of///6D///+e////nf///5v///+a////mP///5b///+V////k////5L///+Q////" +
        "j////43///+L////iv///4j///+H////hf///4T///+C////gf///3////99////fP///3r///95////d////3b///90////c////3H///9v////" +
        "bv///2z///9r////af///2j///9m////Zf///2P///9h////YP///17///9d////W////1r///9Y////V////1X///9T////Uv///1D///9P////" +
        "Tf///0z///9K////Sf///0f///9G////RP///0L///9B////P////z7///88////O////zn///84////Nv///zX///8z////Mv///zD///8u////" +
        "Lf///yv///8q////KP///yf///8l////JP///yL///8h////H////x7///8c////G////xn///8X////Fv///xT///8T////Ef///xD///8O////" +
        "Df///wv///8K////CP///wf///8F////BP///wL///8B//////7///7+///8/v//+/7///n+///3/v//9v7///T+///z/v//8f7///D+///u/v//" +
        "7f7//+v+///q/v//6P7//+f+///l/v//5P7//+L+///h/v//3/7//97+///c/v//2/7//9n+///Y/v//1v7//9X+///T/v//0v7//9D+///P/v//" +
        "zf7//8z+///K/v//yf7//8f+///G/v//xP7//8P+///B/v//wP7//77+//+9/v//u/7//7r+//+4/v//t/7//7X+//+0/v//sv7//7H+//+v/v//" +
        "rv7//6z+//+r/v//qv7//6j+//+n/v//pf7//6T+//+i/v//of7//5/+//+e/v//nP7//5v+//+Z/v//mP7//5b+//+V/v//k/7//5L+//+Q/v//" +
        "j/7//47+//+M/v//i/7//4n+//+I/v//hv7//4X+//+D/v//gv7//4D+//9//v//ff7//3z+//97/v//ef7//3j+//92/v//df7//3P+//9y/v//" +
        "cP7//2/+//9u/v//bP7//2v+//9p/v//aP7//2b+//9l/v//Y/7//2L+//9h/v//X/7//17+//9c/v//W/7//1n+//9Y/v//V/7//1X+//9U/v//" +
        "Uv7//1H+//9P/v//Tv7//03+//9L/v//Sv7//0j+//9H/v//Rv7//0T+//9D/v//Qf7//0D+//8+/v//Pf7//zz+//86/v//Of7//zf+//82/v//" +
        "Nf7//zP+//8y/v//MP7//y/+//8u/v//LP7//yv+//8p/v//KP7//yf+//8l/v//JP7//yL+//8h/v//IP7//x7+//8d/v//HP7//xr+//8Z/v//" +
        "F/7//xb+//8V/v//E/7//xL+//8Q/v//D/7//w7+//8M/v//C/7//wr+//8I/v//B/7//wb+//8E/v//A/7//wH+//8A/v////3///39///8/f//" +
        "+/3///n9///4/f//9/3///X9///0/f//8/3///H9///w/f//7/3//+39///s/f//6/3//+n9///o/f//5v3//+X9///k/f//4v3//+H9///g/f//" +
        "3v3//939///c/f//2/3//9n9///Y/f//1/3//9X9///U/f//0/3//9H9///Q/f//z/3//839///M/f//y/3//8n9///I/f//x/3//8X9///E/f//" +
        "w/3//8L9///A/f//v/3//779//+8/f//u/3//7r9//+5/f//t/3//7b9//+1/f//s/3//7L9//+x/f//sP3//679//+t/f//rP3//6r9//+p/f//" +
        "qP3//6f9//+l/f//pP3//6P9//+i/f//oP3//5/9//+e/f//nP3//5v9//+a/f//mf3//5f9//+W/f//lf3//5T9//+S/f//kf3//5D9//+P/f//" +
        "jf3//4z9//+L/f//iv3//4n9//+H/f//hv3//4X9//+E/f//gv3//4H9//+A/f//f/3//339//98/f//e/3//3r9//95/f//d/3//3b9//91/f//" +
        "dP3//3P9//9x/f//cP3//2/9//9u/f//bf3//2v9//9q/f//af3//2j9//9n/f//Zf3//2T9//9j/f//Yv3//2H9//9f/f//Xv3//139//9c/f//" +
        "W/3//1r9//9Y/f//V/3//1b9//9V/f//VP3//1L9//9R/f//UP3//0/9//9O/f//Tf3//0z9//9K/f//Sf3//0j9//9H/f//Rv3//0X9//9D/f//" +
        "Qv3//0H9//9A/f//P/3//z79//89/f//PP3//zr9//85/f//OP3//zf9//82/f//Nf3//zT9//8y/f//Mf3//zD9//8v/f//Lv3//y39//8s/f//" +
        "K/3//yr9//8o/f//J/3//yb9//8l/f//JP3//yP9//8i/f//If3//yD9//8f/f//Hv3//xz9//8b/f//Gv3//xn9//8Y/f//F/3//xb9//8V/f//" +
        "FP3//xP9//8S/f//Ef3//xD9//8P/f//Df3//wz9//8L/f//Cv3//wn9//8I/f//B/3//wb9//8F/f//BP3//wP9//8C/f//Af3//wD9/////P//" +
        "/vz///38///8/P//+/z///r8///5/P//+Pz///f8///2/P//9fz///P8///y/P//8fz///D8///v/P//7vz//+38///s/P//6/z//+r8///p/P//" +
        "6Pz//+f8///m/P//5fz//+T8///j/P//4/z//+L8///h/P//4Pz//9/8///e/P//3fz//9z8///b/P//2vz//9n8///Y/P//1/z//9b8///V/P//" +
        "1Pz//9P8///S/P//0fz//9D8///P/P//zvz//838///M/P//y/z//8v8///K/P//yfz//8j8///H/P//xvz//8X8///E/P//w/z//8L8///B/P//" +
        "wPz//7/8//+//P//vvz//738//+8/P//u/z//7r8//+5/P//uPz//7f8//+2/P//tvz//7X8//+0/P//s/z//7L8//+x/P//sPz//6/8//+u/P//" +
        "rvz//638//+s/P//q/z//6r8//+p/P//qPz//6j8//+n/P//pvz//6X8//+k/P//o/z//6L8//+i/P//ofz//6D8//+f/P//nvz//538//+d/P//" +
        "nPz//5v8//+a/P//mfz//5j8//+Y/P//l/z//5b8//+V/P//lPz//5P8//+T/P//kvz//5H8//+Q/P//j/z//4/8//+O/P//jfz//4z8//+M/P//" +
        "i/z//4r8//+J/P//iPz//4j8//+H/P//hvz//4X8//+E/P//hPz//4P8//+C/P//gfz//4H8//+A/P//f/z//378//9+/P//ffz//3z8//97/P//" +
        "e/z//3r8//95/P//ePz//3j8//93/P//dvz//3b8//91/P//dPz//3P8//9z/P//cvz//3H8//9w/P//cPz//2/8//9u/P//bvz//238//9s/P//" +
        "bPz//2v8//9q/P//afz//2n8//9o/P//Z/z//2f8//9m/P//Zfz//2X8//9k/P//Y/z//2P8//9i/P//Yfz//2H8//9g/P//X/z//1/8//9e/P//" +
        "Xfz//138//9c/P//W/z//1v8//9a/P//Wfz//1n8//9Y/P//WPz//1f8//9W/P//Vvz//1X8//9U/P//VPz//1P8//9T/P//Uvz//1H8//9R/P//" +
        "UPz//1D8//9P/P//Tvz//078//9N/P//Tfz//0z8//9L/P//S/z//0r8//9K/P//Sfz//0j8//9I/P//R/z//0f8//9G/P//Rvz//0X8//9E/P//" +
        "RPz//0P8//9D/P//Qvz//0L8//9B/P//Qfz//0D8//9A/P//P/z//z78//8+/P//Pfz//z38//88/P//PPz//zv8//87/P//Ovz//zr8//85/P//" +
        "Ofz//zj8//84/P//N/z//zf8//82/P//Nvz//zX8//81/P//NPz//zT8//8z/P//M/z//zL8//8y/P//Mfz//zH8//8w/P//MPz//y/8//8v/P//" +
        "Lvz//y78//8u/P//Lfz//y38//8s/P//LPz//yv8//8r/P//Kvz//yr8//8q/P//Kfz//yn8//8o/P//KPz//yf8//8n/P//J/z//yb8//8m/P//" +
        "Jfz//yX8//8k/P//JPz//yT8//8j/P//I/z//yL8//8i/P//Ivz//yH8//8h/P//IPz//yD8//8g/P//H/z//x/8//8f/P//Hvz//x78//8d/P//" +
        "Hfz//x38//8c/P//HPz//xz8//8b/P//G/z//xv8//8a/P//Gvz//xr8//8Z/P//Gfz//xn8//8Y/P//GPz//xj8//8X/P//F/z//xf8//8W/P//" +
        "Fvz//xb8//8V/P//Ffz//xX8//8U/P//FPz//xT8//8T/P//E/z//xP8//8T/P//Evz//xL8//8S/P//Efz//xH8//8R/P//Efz//xD8//8Q/P//" +
        "EPz//xD8//8P/P//D/z//w/8//8P/P//Dvz//w78//8O/P//Dvz//w38//8N/P//Dfz//w38//8M/P//DPz//wz8//8M/P//C/z//wv8//8L/P//" +
        "C/z//wv8//8K/P//Cvz//wr8//8K/P//Cfz//wn8//8J/P//Cfz//wn8//8J/P//CPz//wj8//8I/P//CPz//wj8//8H/P//B/z//wf8//8H/P//" +
        "B/z//wf8//8G/P//Bvz//wb8//8G/P//Bvz//wb8//8F/P//Bfz//wX8//8F/P//Bfz//wX8//8F/P//Bfz//wT8//8E/P//BPz//wT8//8E/P//" +
        "BPz//wT8//8E/P//A/z//wP8//8D/P//A/z//wP8//8D/P//A/z//wP8//8D/P//A/z//wL8//8C/P//Avz//wL8//8C/P//Avz//wL8//8C/P//" +
        "Avz//wL8//8C/P//Avz//wL8//8C/P//Avz//wH8//8B/P//Afz//wH8//8B/P//Afz//wH8//8B/P//Afz//wH8//8B/P//Afz//wH8//8B/P//" +
        "Afz//wH8//8B/P//Afz//wH8//8B/P//Afz//wH8//8B/P//Afz//wH8//8B/P//Afz//wH8//8B/P//Afz//wH8//8B/P//Afz//wH8//8B/P//" +
        "Afz//wH8//8B/P//Afz//wH8//8B/P//Avz//wL8//8C/P//Avz//wL8//8C/P//Avz//wL8//8C/P//Avz//wL8//8C/P//Avz//wL8//8C/P//" +
        "A/z//wP8//8D/P//A/z//wP8//8D/P//A/z//wP8//8D/P//A/z//wT8//8E/P//BPz//wT8//8E/P//BPz//wT8//8E/P//Bfz//wX8//8F/P//" +
        "Bfz//wX8//8F/P//Bfz//wX8//8G/P//Bvz//wb8//8G/P//Bvz//wb8//8H/P//B/z//wf8//8H/P//B/z//wf8//8I/P//CPz//wj8//8I/P//" +
        "CPz//wn8//8J/P//Cfz//wn8//8J/P//Cfz//wr8//8K/P//Cvz//wr8//8L/P//C/z//wv8//8L/P//C/z//wz8//8M/P//DPz//wz8//8N/P//" +
        "Dfz//w38//8N/P//Dvz//w78//8O/P//Dvz//w/8//8P/P//D/z//w/8//8Q/P//EPz//xD8//8Q/P//Efz//xH8//8R/P//Efz//xL8//8S/P//" +
        "Evz//xP8//8T/P//E/z//xP8//8U/P//FPz//xT8//8V/P//Ffz//xX8//8W/P//Fvz//xb8//8X/P//F/z//xf8//8Y/P//GPz//xj8//8Z/P//" +
        "Gfz//xn8//8a/P//Gvz//xr8//8b/P//G/z//xv8//8c/P//HPz//xz8//8d/P//Hfz//x38//8e/P//Hvz//x/8//8f/P//H/z//yD8//8g/P//" +
        "IPz//yH8//8h/P//Ivz//yL8//8i/P//I/z//yP8//8k/P//JPz//yT8//8l/P//Jfz//yb8//8m/P//J/z//yf8//8n/P//KPz//yj8//8p/P//" +
        "Kfz//yr8//8q/P//Kvz//yv8//8r/P//LPz//yz8//8t/P//Lfz//y78//8u/P//Lvz//y/8//8v/P//MPz//zD8//8x/P//Mfz//zL8//8y/P//" +
        "M/z//zP8//80/P//NPz//zX8//81/P//Nvz//zb8//83/P//N/z//zj8//84/P//Ofz//zn8//86/P//Ovz//zv8//87/P//PPz//zz8//89/P//" +
        "Pfz//z78//8+/P//P/z//0D8//9A/P//Qfz//0H8//9C/P//Qvz//0P8//9D/P//RPz//0T8//9F/P//Rvz//0b8//9H/P//R/z//0j8//9I/P//" +
        "Sfz//0r8//9K/P//S/z//0v8//9M/P//Tfz//038//9O/P//Tvz//0/8//9Q/P//UPz//1H8//9R/P//Uvz//1P8//9T/P//VPz//1T8//9V/P//" +
        "Vvz//1b8//9X/P//WPz//1j8//9Z/P//Wfz//1r8//9b/P//W/z//1z8//9d/P//Xfz//178//9f/P//X/z//2D8//9h/P//Yfz//2L8//9j/P//" +
        "Y/z//2T8//9l/P//Zfz//2b8//9n/P//Z/z//2j8//9p/P//afz//2r8//9r/P//bPz//2z8//9t/P//bvz//278//9v/P//cPz//3D8//9x/P//" +
        "cvz//3P8//9z/P//dPz//3X8//92/P//dvz//3f8//94/P//ePz//3n8//96/P//e/z//3v8//98/P//ffz//378//9+/P//f/z//4D8//+B/P//" +
        "gfz//4L8//+D/P//hPz//4T8//+F/P//hvz//4f8//+I/P//iPz//4n8//+K/P//i/z//4v8//+M/P//jfz//478//+P/P//j/z//5D8//+R/P//" +
        "kvz//5P8//+T/P//lPz//5X8//+W/P//l/z//5j8//+Y/P//mfz//5r8//+b/P//nPz//538//+d/P//nvz//5/8//+g/P//ofz//6L8//+i/P//" +
        "o/z//6T8//+l/P//pvz//6f8//+o/P//qPz//6n8//+q/P//q/z//6z8//+t/P//rvz//678//+v/P//sPz//7H8//+y/P//s/z//7T8//+1/P//" +
        "tvz//7b8//+3/P//uPz//7n8//+6/P//u/z//7z8//+9/P//vvz//7/8//+//P//wPz//8H8///C/P//w/z//8T8///F/P//xvz//8f8///I/P//" +
        "yfz//8r8///L/P//y/z//8z8///N/P//zvz//8/8///Q/P//0fz//9L8///T/P//1Pz//9X8///W/P//1/z//9j8///Z/P//2vz//9v8///c/P//" +
        "3fz//978///f/P//4Pz//+H8///i/P//4/z//+P8///k/P//5fz//+b8///n/P//6Pz//+n8///q/P//6/z//+z8///t/P//7vz//+/8///w/P//" +
        "8fz///L8///z/P//9fz///b8///3/P//+Pz///n8///6/P//+/z///z8///9/P///vz////8//8A/f//Af3//wL9//8D/f//BP3//wX9//8G/f//" +
        "B/3//wj9//8J/f//Cv3//wv9//8M/f//Df3//w79//8Q/f//Ef3//xL9//8T/f//FP3//xX9//8W/f//F/3//xj9//8Z/f//Gv3//xv9//8c/f//" +
        "Hv3//x/9//8g/f//If3//yL9//8j/f//JP3//yX9//8m/f//J/3//yj9//8q/f//K/3//yz9//8t/f//Lv3//y/9//8w/f//Mf3//zL9//80/f//" +
        "Nf3//zb9//83/f//OP3//zn9//86/f//PP3//z39//8+/f//P/3//0D9//9B/f//Qv3//0P9//9F/f//Rv3//0f9//9I/f//Sf3//0r9//9M/f//" +
        "Tf3//079//9P/f//UP3//1H9//9S/f//VP3//1X9//9W/f//V/3//1j9//9a/f//W/3//1z9//9d/f//Xv3//1/9//9h/f//Yv3//2P9//9k/f//" +
        "Zf3//2f9//9o/f//af3//2r9//9r/f//bf3//279//9v/f//cP3//3H9//9z/f//dP3//3X9//92/f//d/3//3n9//96/f//e/3//3z9//99/f//" +
        "f/3//4D9//+B/f//gv3//4T9//+F/f//hv3//4f9//+J/f//iv3//4v9//+M/f//jf3//4/9//+Q/f//kf3//5L9//+U/f//lf3//5b9//+X/f//" +
        "mf3//5r9//+b/f//nP3//579//+f/f//oP3//6L9//+j/f//pP3//6X9//+n/f//qP3//6n9//+q/f//rP3//639//+u/f//sP3//7H9//+y/f//" +
        "s/3//7X9//+2/f//t/3//7n9//+6/f//u/3//7z9//++/f//v/3//8D9///C/f//w/3//8T9///F/f//x/3//8j9///J/f//y/3//8z9///N/f//" +
        "z/3//9D9///R/f//0/3//9T9///V/f//1/3//9j9///Z/f//2/3//9z9///d/f//3v3//+D9///h/f//4v3//+T9///l/f//5v3//+j9///p/f//" +
        "6v3//+z9///t/f//7/3///D9///x/f//8/3///T9///1/f//9/3///j9///5/f//+/3///z9///9/f////3//wD+//8B/v//A/7//wT+//8G/v//" +
        "B/7//wj+//8K/v//C/7//wz+//8O/v//D/7//xD+//8S/v//E/7//xX+//8W/v//F/7//xn+//8a/v//HP7//x3+//8e/v//IP7//yH+//8i/v//" +
        "JP7//yX+//8n/v//KP7//yn+//8r/v//LP7//y7+//8v/v//MP7//zL+//8z/v//Nf7//zb+//83/v//Of7//zr+//88/v//Pf7//z7+//9A/v//" +
        "Qf7//0P+//9E/v//Rv7//0f+//9I/v//Sv7//0v+//9N/v//Tv7//0/+//9R/v//Uv7//1T+//9V/v//V/7//1j+//9Z/v//W/7//1z+//9e/v//" +
        "X/7//2H+//9i/v//Y/7//2X+//9m/v//aP7//2n+//9r/v//bP7//27+//9v/v//cP7//3L+//9z/v//df7//3b+//94/v//ef7//3v+//98/v//" +
        "ff7//3/+//+A/v//gv7//4P+//+F/v//hv7//4j+//+J/v//i/7//4z+//+O/v//j/7//5D+//+S/v//k/7//5X+//+W/v//mP7//5n+//+b/v//" +
        "nP7//57+//+f/v//of7//6L+//+k/v//pf7//6f+//+o/v//qf7//6v+//+s/v//rv7//6/+//+x/v//sv7//7T+//+1/v//t/7//7j+//+6/v//" +
        "u/7//73+//++/v//wP7//8H+///D/v//xP7//8b+///H/v//yf7//8r+///M/v//zf7//8/+///Q/v//0v7//9P+///V/v//1v7//9j+///Z/v//" +
        "2/7//9z+///e/v//3/7//+H+///i/v//5P7//+X+///n/v//6P7//+r+///r/v//7f7//+7+///w/v//8f7///P+///0/v//9v7///f+///5/v//" +
        "+v7///z+///+/v////7//wH///8C////BP///wX///8H////CP///wr///8L////Df///w7///8Q////Ef///xP///8U////Fv///xf///8Z////" +
        "G////xz///8e////H////yH///8i////JP///yX///8n////KP///yr///8r////Lf///y7///8w////Mv///zP///81////Nv///zj///85////" +
        "O////zz///8+////P////0H///9C////RP///0b///9H////Sf///0r///9M////Tf///0////9Q////Uv///1P///9V////V////1j///9a////" +
        "W////13///9e////YP///2H///9j////Zf///2b///9o////af///2v///9s////bv///2////9x////c////3T///92////d////3n///96////" +
        "fP///33///9/////gf///4L///+E////hf///4f///+I////iv///4v///+N////j////5D///+S////k////5X///+W////mP///5n///+b////" +
        "nf///57///+g////of///6P///+k////pv///6j///+p////q////6z///+u////r////7H///+z////tP///7b///+3////uf///7r///+8////" +
        "vf///7/////B////wv///8T////F////x////8j////K////zP///83////P////0P///9L////T////1f///9f////Y////2v///9v////d////" +
        "3v///+D////i////4////+X////m////6P///+n////r////7f///+7////w////8f////P////0////9v////j////5////+/////z////+////" +
        "/////w=="
        // END ORIGINAL SINE TABLE
    );

    /// <summary>
    /// Low signed EAX from 0086fab0 for an already-binary64 input, with masked
    /// invalid exceptions. Truncate to SIGNED QWORD, then take low DWORD; this is
    /// not a saturating or direct int conversion. Nonfinite/out-of-QWORD inputs
    /// yield integer indefinite 80000000:00000000, hence zero. This binary64 API
    /// does not represent an arbitrary 80-bit FPATAN result or x87 status flags.
    /// </summary>
    public static int FtolLowEax(double value)
    {
        const double Limit = 9223372036854775808.0; // Exactly 2^63.
        if (double.IsNaN(value) || value >= Limit || value < -Limit) return 0;
        return unchecked((int)(long)Math.Truncate(value));
    }

    /// <summary>
    /// 006b2780: FILD signed DWORD; FSQRT; 0086fab0 truncating FISTP signed QWORD.
    /// Negative input produces masked x87 indefinite 80000000:00000000, hence
    /// low EAX zero, NOT Int32.MinValue. The caller owns prior DWORD overflow.
    /// </summary>
    public static int SqrtTruncated(int squared)
    {
        if (squared < 0) return 0;
        // Integer bisection avoids a host floating-point rounding dependency.
        // For this signed-DWORD domain every positive integer boundary is exact
        // in x87 PC53/PC64; the FSQRT + truncation result is floor(sqrt(n)).
        int low = 0, high = 46341;
        while (low + 1 < high)
        {
            int middle = low + (high - low) / 2;
            if ((long)middle * middle <= squared) low = middle;
            else high = middle;
        }
        return low;
    }
}
