using System;
using Keen.VRage.Library.Mathematics;

namespace ClientPlugin.Record;

/// <summary>Numbers in the recording: always with a decimal point, whatever the Windows language is.</summary>
internal static class Format
{
    public static string Vec(Vector3 v) => FormattableString.Invariant($"({v.X:0.###},{v.Y:0.###},{v.Z:0.###})");

    public static string World(Vector3D v) => FormattableString.Invariant($"({v.X:0.00},{v.Y:0.00},{v.Z:0.00})");

    public static string Rotation(Quaternion q) => FormattableString.Invariant($"({q.X:0.#####},{q.Y:0.#####},{q.Z:0.#####},{q.W:0.#####})");
}
