using ChargeWidget.Core;
using ChargeWidget.Providers.Bluetooth;

namespace ChargeWidget.Tests.Bluetooth;

/// <summary>PLAN P3.5: device category → row icon kind.</summary>
public class BluetoothKindMapperTests
{
    [Theory]
    [InlineData("Input.Mouse", "Mouse")] // observed on Epic M1
    [InlineData("Input.Keyboard", "Keyboard")]
    [InlineData("Input.Gaming", "Gamepad")]
    [InlineData("Audio.Headphone", "Headset")]
    [InlineData("Audio.Headset", "Headset")]
    [InlineData("Audio.Speaker", "Speaker")]
    [InlineData("Communication.Phone", "Phone")]
    [InlineData("Other", "Generic")]
    public void FromCategories(string category, string expected) =>
        Assert.Equal(Enum.Parse<DeviceKind>(expected), BluetoothKindMapper.FromCategories([category]));

    [Fact]
    public void FromCategories_NullOrEmpty_IsGeneric()
    {
        Assert.Equal(DeviceKind.Generic, BluetoothKindMapper.FromCategories(null));
        Assert.Equal(DeviceKind.Generic, BluetoothKindMapper.FromCategories([]));
    }

    [Theory]
    [InlineData(0x240404u, "Headset")]  // audio/video: wearable headset
    [InlineData(0x240418u, "Headset")]  // audio/video: headphones
    [InlineData(0x240414u, "Speaker")]  // audio/video: loudspeaker
    [InlineData(0x002580u, "Mouse")]    // peripheral: pointing device
    [InlineData(0x002540u, "Keyboard")] // peripheral: keyboard
    [InlineData(0x002508u, "Gamepad")]  // peripheral: gamepad
    [InlineData(0x5A020Cu, "Phone")]    // phone: smartphone
    [InlineData(0x000104u, "Generic")]  // computer
    public void FromClassOfDevice(uint cod, string expected) =>
        Assert.Equal(Enum.Parse<DeviceKind>(expected), BluetoothKindMapper.FromClassOfDevice(cod));
}
