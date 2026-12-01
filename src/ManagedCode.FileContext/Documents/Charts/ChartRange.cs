using System.Runtime.InteropServices;

namespace ManagedCode.FileContext;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ChartRange(double Minimum, double Maximum)
{
    public double Scale(double value) => (value - Minimum) / (Maximum - Minimum);
    public double At(double fraction) => Minimum + fraction * (Maximum - Minimum);

    public static ChartRange Cover(IEnumerable<double> values, bool includeZero = false)
    {
        var minimum = includeZero ? 0d : double.PositiveInfinity;
        var maximum = includeZero ? 0d : double.NegativeInfinity;
        foreach (var value in values)
        {
            minimum = Math.Min(minimum, value);
            maximum = Math.Max(maximum, value);
        }

        return minimum >= maximum ? new(minimum - 1, maximum + 1) : new(minimum, maximum);
    }
}
