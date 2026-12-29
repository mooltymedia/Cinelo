using System.Windows.Media;
using MooltyMovie.Core.Movies;

namespace MooltyMovie.Services;

public interface IPosterImageLoader
{
    Task<ImageSource?> LoadAsync(Movie movie, CancellationToken cancellationToken = default);
}
