namespace Cephalon.Extensions;

public static class GuidGenerator
{
    public static Guid NewGuid()
        => Guid.CreateVersion7();

    public static string NewString(string format = "D")
        => NewGuid().ToString(format);
}
