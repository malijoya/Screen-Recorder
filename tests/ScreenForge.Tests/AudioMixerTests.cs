using ScreenForge.Core.Services;
using Xunit;

namespace ScreenForge.Tests;

public sealed class AudioMixerTests
{
    [Fact]
    public void Mix_CombinesSystemAndMicWithVolumeAndClamping()
    {
        using var mixer = new AudioMixer();
        float[] system = [0.5f, -0.5f, 0.8f];
        float[] mic = [0.25f, -0.25f, 0.6f];
        float[] output = new float[3];

        mixer.Mix(system, 1.0f, mic, 1.0f, output);

        Assert.Equal(0.75f, output[0], precision: 4);
        Assert.Equal(-0.75f, output[1], precision: 4);
        Assert.Equal(1.0f, output[2], precision: 4); // Clamped from 1.4f
    }

    [Fact]
    public void Mix_HandlesMismatchedLengths()
    {
        using var mixer = new AudioMixer();
        float[] system = [0.4f, 0.4f];
        float[] mic = [0.2f];
        float[] output = new float[2];

        mixer.Mix(system, 0.5f, mic, 1.0f, output);

        Assert.Equal(0.4f, output[0], precision: 4); // 0.4*0.5 + 0.2*1.0
        Assert.Equal(0.2f, output[1], precision: 4); // 0.4*0.5 + 0
    }
}
