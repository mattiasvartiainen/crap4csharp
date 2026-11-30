#nullable enable
public static class MetricCalibration
{
    public static int Plain() => 1;

    public static int Partial(bool value)
    {
        return value
            ? 1
            : 0;
    }

    public static int Uncovered(bool left, bool right)
    {
        return left && right ? 1 : 0;
    }

    public static int Unknown(bool value) => value ? 1 : 0;
}
