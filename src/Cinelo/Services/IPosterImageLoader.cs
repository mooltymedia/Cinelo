using System.Windows.Media;
using Cinelo.Core.Movies;

namespace Cinelo.Services;

public interface IPosterImageLoader
{
    Task<ImageSource?> LoadAsync(Movie movie, CancellationToken cancellationToken = default);
}
