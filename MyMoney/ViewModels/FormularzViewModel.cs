using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyMoney.Models;
using MyMoney.Services;

namespace MyMoney.ViewModels;

public partial class FormularzViewModel : ObservableObject, IQueryAttributable
{
    private readonly TransakcjeBaza _baza;
    private int _id;

    public List<string> Kategorie { get; } = new()
    {
        "Jedzenie", "Pensja", "Transport", "Rachunki", "Rozrywka", "Inne"
    };

    [ObservableProperty]
    private string _tytul = "Nowa transakcja";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ZapiszCommand))]
    private string _opis = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ZapiszCommand))]
    private string _kwotaTekst = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ZapiszCommand))]
    private string? _kategoria;

    [ObservableProperty]
    private DateTime _data = DateTime.Today;

    [ObservableProperty]
    private bool _czyPrzychod;

    [ObservableProperty]
    private string _bladOpisu = "";

    [ObservableProperty]
    private string _bladKwoty = "";

    [ObservableProperty]
    private string _bladKategorii = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaZdjecie))]
    private string? _zdjeciePath;

    public bool MaZdjecie => !string.IsNullOrEmpty(ZdjeciePath);

    private string? _staraSciezka;

    [RelayCommand]
    private async Task ZrobZdjecie()
    {
        try
        {
            if (!MediaPicker.Default.IsCaptureSupported)
            {
                await Shell.Current.DisplayAlert("Aparat niedostępny",
                    "To urządzenie nie obsługuje aparatu. Możesz wybrać zdjęcie z galerii.", "OK");
                return;
            }

            var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
            if (status != PermissionStatus.Granted)
                status = await Permissions.RequestAsync<Permissions.Camera>();

            if (status != PermissionStatus.Granted)
            {
                await Shell.Current.DisplayAlert("Brak zgody na aparat",
                    "Bez zgody na aparat nie zrobisz zdjęcia. Możesz wybrać zdjęcie z galerii.", "OK");
                return;
            }

            var plik = await MediaPicker.Default.CapturePhotoAsync();
            await UstawZdjecieAsync(plik);
        }
        catch (PermissionException)
        {
            await Shell.Current.DisplayAlert("Brak zgody na aparat",
                "Bez zgody na aparat nie zrobisz zdjęcia. Możesz wybrać zdjęcie z galerii.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Błąd", $"Nie udało się zrobić zdjęcia: {ex.Message}", "OK");
        }
    }

    [RelayCommand]
    private async Task WybierzZGalerii()
    {
        try
        {
            var plik = await MediaPicker.Default.PickPhotoAsync();
            await UstawZdjecieAsync(plik);
        }
        catch (PermissionException)
        {
            await Shell.Current.DisplayAlert("Brak zgody",
                "Bez dostępu do zdjęć nie wybierzesz obrazu. Możesz dodać transakcję bez zdjęcia.", "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Błąd", $"Nie udało się wybrać zdjęcia: {ex.Message}", "OK");
        }
    }

    [RelayCommand]
    private void UsunZdjecie() => ZdjeciePath = null;

    // Kopiujemy do AppDataDirectory, bo plik z aparatu jest tymczasowy.
    private async Task UstawZdjecieAsync(FileResult? plik)
    {
        if (plik is null)
            return; // użytkownik zrezygnował

        var nowa = Path.Combine(FileSystem.AppDataDirectory,
            $"foto_{Guid.NewGuid():N}{Path.GetExtension(plik.FileName)}");
        await using (var zrodlo = await plik.OpenReadAsync())
        await using (var cel = File.Create(nowa))
            await zrodlo.CopyToAsync(cel);

        UsunPlikJesliNowy(ZdjeciePath);
        ZdjeciePath = nowa;
    }

    // Kasujemy tylko pliki dodane w tej sesji formularza (nie oryginał z bazy).
    private void UsunPlikJesliNowy(string? sciezka)
    {
        if (string.IsNullOrEmpty(sciezka) || sciezka == _staraSciezka)
            return;
        try { File.Delete(sciezka); } catch { }
    }

    public FormularzViewModel(TransakcjeBaza baza)
    {
        _baza = baza;
        Sprawdz();
    }

    partial void OnOpisChanged(string value) => Sprawdz();
    partial void OnKwotaTekstChanged(string value) => Sprawdz();
    partial void OnKategoriaChanged(string? value) => Sprawdz();

    // Akceptujemy przecinek i kropkę dziesiętną, bez separatorów tysięcy.
    private bool SprobujOdczytacKwote(out decimal kwota) => decimal.TryParse(
        (KwotaTekst ?? "").Trim().Replace(',', '.'),
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
        CultureInfo.InvariantCulture, out kwota);

    private void Sprawdz()
    {
        BladOpisu = string.IsNullOrWhiteSpace(Opis) ? "Podaj opis transakcji." : "";
        BladKwoty = !SprobujOdczytacKwote(out var kwota)
            ? "Wpisz poprawną kwotę, np. 125,50."
            : kwota <= 0
                ? "Kwota musi być większa od zera."
                : decimal.Round(kwota, 2) != kwota
                    ? "Kwota może mieć najwyżej dwa miejsca po przecinku."
                    : "";
        BladKategorii = Kategoria is null || !Kategorie.Contains(Kategoria)
            ? "Wybierz kategorię." : "";
    }

    private bool MoznaZapisac() =>
        BladOpisu.Length == 0 && BladKwoty.Length == 0 && BladKategorii.Length == 0;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("Transakcja", out var value) || value is not Transaction transakcja)
            return;

        _id = transakcja.Id;
        Opis = transakcja.Opis;
        KwotaTekst = transakcja.Kwota.ToString(CultureInfo.CurrentCulture);
        Data = transakcja.Data;
        CzyPrzychod = transakcja.CzyPrzychod;
        Kategoria = transakcja.Kategoria;
        _staraSciezka = transakcja.ZdjeciePath;
        ZdjeciePath = transakcja.ZdjeciePath;
        Tytul = "Edycja";
        Sprawdz();
        ZapiszCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(MoznaZapisac))]
    private async Task Zapisz()
    {
        Sprawdz();
        if (!MoznaZapisac() || !SprobujOdczytacKwote(out var kwota))
            return;

        await _baza.ZapiszAsync(new Transaction
        {
            Id = _id,
            Opis = Opis.Trim(),
            Kwota = kwota,
            Data = Data,
            CzyPrzychod = CzyPrzychod,
            Kategoria = Kategoria!,
            ZdjeciePath = ZdjeciePath
        });
        // Stare zdjęcie zastąpione lub usunięte — sprzątamy plik.
        if (_staraSciezka != ZdjeciePath && !string.IsNullOrEmpty(_staraSciezka))
            try { File.Delete(_staraSciezka); } catch { }
        _staraSciezka = ZdjeciePath;
        await Shell.Current.GoToAsync(_id == 0 ? ".." : "../..");
    }

    [RelayCommand]
    private async Task Anuluj()
    {
        UsunPlikJesliNowy(ZdjeciePath);
        await Shell.Current.GoToAsync("..");
    }
}
