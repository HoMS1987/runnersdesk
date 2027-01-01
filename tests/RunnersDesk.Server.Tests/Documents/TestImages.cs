namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Pictures for the tests.</summary>
internal static class TestImages
{
    /// <summary>A green square of 4 by 4 pixels.</summary>
    internal static byte[] Png { get; } = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAIAAAAmkwkpAAAAE0lEQVR4nGPkjvVjgAEmOAsvBwAkTQC+f8tFGQAAAABJRU5ErkJggg==");

    /// <summary>Half transparent, 8 pixels wide and 2 high.</summary>
    internal static byte[] Wide { get; } = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAgAAAACCAYAAABllJ3tAAAAE0lEQVR42mOUy7ZqYMADmBgIAABQagFH0wGAxAAAAABJRU5ErkJggg==");

    /// <summary>A green JPEG, 8 pixels wide and 4 high.</summary>
    internal static byte[] Jpeg { get; } = Convert.FromBase64String("/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDABQODxIPDRQSEBIXFRQYHjIhHhwcHj0sLiQySUBMS0dARkVQWnNiUFVtVkVGZIhlbXd7gYKBTmCNl4x9lnN+gXz/2wBDARUXFx4aHjshITt8U0ZTfHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHx8fHz/wAARCAAEAAgDASIAAhEBAxEB/8QAFQABAQAAAAAAAAAAAAAAAAAAAAX/xAAUEAEAAAAAAAAAAAAAAAAAAAAA/8QAFQEBAQAAAAAAAAAAAAAAAAAAAwT/xAAUEQEAAAAAAAAAAAAAAAAAAAAA/9oADAMBAAIRAxEAPwCWAJE//9k=");

    /// <summary>One pixel as a Windows bitmap. Read as a PNG, its first bytes would give a size that fits.</summary>
    internal static byte[] Bitmap { get; } = Convert.FromBase64String("Qk06AAAAAAAAADYAAAAoAAAAAQAAAAEAAAABABgAAAAAAAQAAAATCwAAEwsAAAAAAAAAAAAAOmseAA==");

    /// <summary>One pixel wider than a logo may be.</summary>
    internal static byte[] TooWide { get; } = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAyEAAAABCAYAAADJqqFYAAAAGklEQVR42u3BMQEAAADCoPVPbQsvoAAAAI4GDIUAAfiSL2IAAAAASUVORK5CYII=");

    /// <summary>One pixel higher than a logo may be.</summary>
    internal static byte[] TooHigh { get; } = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAMhCAYAAAApUdsiAAAAG0lEQVR42u3BMQEAAADCoPVPbQ0PoAAAAIALAw+lAAGUKE6iAAAAAElFTkSuQmCC");
}
