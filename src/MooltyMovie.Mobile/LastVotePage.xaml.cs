using MooltyMovie.ViewModels;

namespace MooltyMovie.Mobile;

public partial class LastVotePage : ContentPage
{
    private readonly DuelViewModel _duel;

    public LastVotePage(DuelViewModel duel)
    {
        _duel = duel;
        InitializeComponent();
        BindingContext = duel;
    }

    private async void OnUndoClicked(object? sender, EventArgs e)
    {
        await Navigation.PopModalAsync();
        if (_duel.UndoCommand.CanExecute(null))
        {
            await _duel.UndoCommand.ExecuteAsync(null);
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e) => await Navigation.PopModalAsync();
}
