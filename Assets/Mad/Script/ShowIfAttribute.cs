using System;
using UnityEngine;

/// <summary>
/// Tampilkan field di Inspector hanya kalau field lain (enum) bernilai tertentu.
/// Contoh: [ShowIf(nameof(mode), OpenMode.Rotate)]
/// </summary>
public sealed class ShowIfAttribute : PropertyAttribute
{
    public readonly string fieldName;
    public readonly int expectedEnumIndex;

    public ShowIfAttribute(string fieldName, object expectedValue)
    {
        this.fieldName = fieldName;
        expectedEnumIndex = Convert.ToInt32(expectedValue);
    }
}
