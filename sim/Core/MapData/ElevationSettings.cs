public class ElevationSettings
{
    public static int deepWaterElevation { get; private set; } = -3;
    public static int waterElevation { get; private set; } = -2;
    public static int shallowWaterElevation { get; private set; } = -1;
    public static int lowlandElevation { get; private set; } = -1;
    public static int landElevation { get; private set; } = 0;
    public static int sandElevation { get; private set; } = 0;
    public static int hillElevation { get; private set; } = 1;
    public static int highlandElevation { get; private set; } = 2;
    public static int mountainElevation { get; private set; } = 3;
    public static int peakElevation { get; private set; } = 4;
    public static int drylandElevation { get; private set; } = 1;
    public static int swampElevation { get; private set; } = 0;
    public static int swampLowlandElevation { get; private set; } = -1;
    public static int snowElevation { get; private set; } = 3;
}
