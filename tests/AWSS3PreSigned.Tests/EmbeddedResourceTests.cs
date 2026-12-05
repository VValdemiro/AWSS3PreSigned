using System.Reflection;
using NUnit.Framework;
using OutSystems.ExternalLibraries.SDK;

namespace AWSS3PreSigned.Tests;

/// <summary>
/// Verifies that the icon PNG is correctly embedded in the assembly and that
/// the IconResourceName in [OSInterface] matches the actual embedded resource name.
/// These tests run against the built DLL — they confirm the packaging is correct
/// before the ZIP is created.
/// </summary>
[TestFixture]
public class EmbeddedResourceTests
{
    // The expected resource name, derived from:
    //   AssemblyName  : AWSS3PreSigned.ExternalLogic
    //   Folder        : resources/
    //   Filename      : awss3presigned.png
    // Result         : AWSS3PreSigned.ExternalLogic.resources.awss3presigned.png
    private const string ExpectedResourceName =
        "AWSS3PreSigned.ExternalLogic.resources.awss3presigned.png";

    // The [OSInterface] value must match ExpectedResourceName exactly.
    private const string ExpectedIconResourceName =
        "AWSS3PreSigned.ExternalLogic.resources.awss3presigned.png";

    private static readonly Assembly LibraryAssembly =
        typeof(AWSS3PreSigned.ExternalLogic.IS3PreSignedService).Assembly;

    [Test]
    public void Icon_EmbeddedResource_ExistsInAssembly()
    {
        var resources = LibraryAssembly.GetManifestResourceNames();
        Assert.That(resources, Contains.Item(ExpectedResourceName),
            $"Embedded resource '{ExpectedResourceName}' not found. " +
            $"Available resources: [{string.Join(", ", resources)}]");
    }

    [Test]
    public void Icon_EmbeddedResource_IsReadableAndNonEmpty()
    {
        using var stream = LibraryAssembly.GetManifestResourceStream(ExpectedResourceName);
        Assert.That(stream, Is.Not.Null,
            $"Could not open embedded resource stream for '{ExpectedResourceName}'.");
        Assert.That(stream!.Length, Is.GreaterThan(0),
            "Embedded resource stream is empty.");
    }

    [Test]
    public void Icon_EmbeddedResource_HasPngMagicBytes()
    {
        using var stream = LibraryAssembly.GetManifestResourceStream(ExpectedResourceName)!;
        // PNG magic bytes: 0x89 0x50 0x4E 0x47 (‰PNG)
        var header = new byte[4];
        var bytesRead = stream.Read(header, 0, 4);
        Assert.That(bytesRead, Is.EqualTo(4), "Could not read PNG header.");
        Assert.That(header[0], Is.EqualTo(0x89), "Byte 0: expected 0x89 (PNG magic).");
        Assert.That(header[1], Is.EqualTo(0x50), "Byte 1: expected 0x50 ('P').");
        Assert.That(header[2], Is.EqualTo(0x4E), "Byte 2: expected 0x4E ('N').");
        Assert.That(header[3], Is.EqualTo(0x47), "Byte 3: expected 0x47 ('G').");
    }

    [Test]
    public void OSInterface_IconResourceName_MatchesEmbeddedResource()
    {
        // Read the IconResourceName from the [OSInterface] attribute on the interface
        var interfaceType = typeof(AWSS3PreSigned.ExternalLogic.IS3PreSignedService);
        var attr = interfaceType.GetCustomAttribute<OSInterfaceAttribute>();

        Assert.That(attr, Is.Not.Null,
            "IS3PreSignedService must have an [OSInterface] attribute.");

        Assert.That(attr!.IconResourceName, Is.EqualTo(ExpectedIconResourceName),
            $"[OSInterface].IconResourceName must be '{ExpectedIconResourceName}'. " +
            $"Got: '{attr.IconResourceName}'");
    }

    [Test]
    public void OSInterface_IconResourceName_ResourceActuallyExistsInAssembly()
    {
        var interfaceType = typeof(AWSS3PreSigned.ExternalLogic.IS3PreSignedService);
        var attr = interfaceType.GetCustomAttribute<OSInterfaceAttribute>()!;
        var iconName = attr.IconResourceName;

        var resources = LibraryAssembly.GetManifestResourceNames();
        Assert.That(resources, Contains.Item(iconName),
            $"The resource named in [OSInterface].IconResourceName ('{iconName}') " +
            $"is not embedded in the assembly. " +
            $"Available: [{string.Join(", ", resources)}]");
    }
}
