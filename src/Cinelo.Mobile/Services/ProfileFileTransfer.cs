using Cinelo.Core.Exchange;
using Cinelo.Core.Localization;
using Cinelo.Core.Profiles;

namespace Cinelo.Mobile;

public sealed class ProfileFileTransfer(IProfileExchange exchange)
{
    private static readonly PickOptions _pickOptions = new()
    {
        PickerTitle = Strings.Exchange_Import,
        FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
        {
            [DevicePlatform.Android] = new[] { "*/*" },
            [DevicePlatform.iOS] = new[] { "public.data" },
            [DevicePlatform.WinUI] = new[] { ProfileFile.Extension },
        }),
    };

    public async Task ShareAsync(Profile profile, Rect origin)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var directory = Path.Combine(FileSystem.CacheDirectory, "export");
        Directory.CreateDirectory(directory);
        foreach (var previous in Directory.EnumerateFiles(directory, $"*{ProfileFile.Extension}"))
        {
            File.Delete(previous);
        }

        var path = Path.Combine(directory, exchange.GetFileName(profile.Name));
        await using (var stream = File.Create(path))
        {
            await exchange.ExportAsync(profile.Id, stream);
        }

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = Path.GetFileNameWithoutExtension(path),
            File = new ShareFile(path, "application/octet-stream"),
            PresentationSourceBounds = origin,
        });
    }

    public async Task<ProfileFile?> PickAsync()
    {
        var picked = await FilePicker.Default.PickAsync(_pickOptions);
        if (picked is null)
        {
            return null;
        }

        await using var stream = await picked.OpenReadAsync();
        return await exchange.ReadAsync(stream);
    }
}
