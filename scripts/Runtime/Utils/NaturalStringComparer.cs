using System.Text.RegularExpressions;
using Godot;
using System.Collections.Generic;
public sealed class NaturalStringComparer : IComparer<string>
{
	private static readonly Regex _regex = new Regex(@"\d+|\D+", RegexOptions.Compiled);

	public int Compare(string? a, string? b)
	{
		if (a == null) return b == null ? 0 : -1;
		if (b == null) return 1;

		var aParts = _regex.Matches(a);
		var bParts = _regex.Matches(b);

		int count = Mathf.Min(aParts.Count, bParts.Count);

		for (int i = 0; i < count; i++)
		{
			var aPart = aParts[i].Value;
			var bPart = bParts[i].Value;

			bool aIsNumber = int.TryParse(aPart, out int aNum);
			bool bIsNumber = int.TryParse(bPart, out int bNum);

			if (aIsNumber && bIsNumber)
			{
				int numCompare = aNum.CompareTo(bNum);
				if (numCompare != 0)
					return numCompare;
			}
			else
			{
				int strCompare = string.Compare(aPart, bPart, System.StringComparison.OrdinalIgnoreCase);
				if (strCompare != 0)
					return strCompare;
			}
		}

		return aParts.Count.CompareTo(bParts.Count);
	}
}
