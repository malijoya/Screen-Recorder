using ScreenForge.Core.Interfaces;

namespace ScreenForge.Core.Services;

/// <summary>
/// Mixes system audio and microphone float PCM streams with independent volume control and clipping protection.
/// </summary>
public sealed class AudioMixer : IAudioMixer
{
    public void Mix(
        ReadOnlySpan<float> systemSamples,
        float systemVolume,
        ReadOnlySpan<float> micSamples,
        float micVolume,
        Span<float> output)
    {
        int len = output.Length;
        for (int i = 0; i < len; i++)
        {
            float sys = i < systemSamples.Length ? systemSamples[i] * systemVolume : 0f;
            float mic = i < micSamples.Length ? micSamples[i] * micVolume : 0f;
            float mixed = sys + mic;
            output[i] = Math.Clamp(mixed, -1.0f, 1.0f);
        }
    }

    public void Reset()
    {
        // Stateless per-buffer mixer; nothing to reset.
    }

    public void Dispose()
    {
        // No unmanaged resources.
    }
}
