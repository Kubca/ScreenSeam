namespace ScreenSeam.Sound;

internal sealed record SoundChannels(SoundOutput[] Outputs, Dictionary<string, string> Current);

internal interface ISoundMixer
{
    Task<SoundChannels?> ReadChannels();

    Task SetOutput(string channel, string output);

    void Forget();
}
