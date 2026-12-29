using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using BullBrainDump.Core;
using BullBrainDump.Views;
using Microsoft.Win32;

namespace BullBrainDump;

/// <summary>Hauptfenster: Startseite, Editor und Eigenschaften, Dateien öffnen und speichern, Schutz vor Datenverlust.</summary>
public partial class MainWindow : Window
{
    private const string FileFilter = "OPML-Karte (*.opml)|*.opml|Alle Dateien (*.*)|*.*";

    private readonly AppSettings _settings = SettingsStore.Load();
    private readonly Workspace _workspace = new();
    private readonly Recovery _recovery = new();
    private readonly DispatcherTimer _backup = new() { Interval = TimeSpan.FromSeconds(15) };
    private readonly StartView _start;
    private readonly EditorView _editor;
    private readonly SettingsView _properties;
    private int _backedUp;
    private bool _asking;
    private bool _mapOpen; // auch wenn gerade die Eigenschaften davor liegen

    public MainWindow(string? file)
    {
        ThemeManager.Apply(_settings.Theme); // vor dem Aufbau, damit alle Ressourcen da sind
        SourceInitialized += (_, _) => ThemeManager.ColorTitleBar(this);
        InitializeComponent();
        _start = new StartView(_settings);
        _editor = new EditorView(_workspace, _settings);
        _properties = new SettingsView(_settings, _workspace, _recovery.OldVersionsFolder);
        _backedUp = _workspace.Version;

        _start.NewRequested += NewMap;
        _start.OpenRequested += AskAndOpen;
        _start.RecentSelected += path => Open(path);
        _start.SettingsRequested += () => ShowSettings(null);
        _editor.SettingsRequested += ShowSettings;
        _properties.Done += () =>
        {
            SettingsStore.Save(_settings);
            if (_mapOpen)
            {
                Host.Content = _editor;
                Dispatcher.BeginInvoke(_editor.ApplySettings, DispatcherPriority.Loaded);
            }
            else ShowStart();
        };
        _editor.StartRequested += () =>
        {
            if (ConfirmLeave()) ShowStart();
        };
        _editor.SaveRequested += () => Save();
        _editor.SaveAsRequested += () => SaveAs();
        _workspace.Changed += UpdateTitle;

        _backup.Tick += (_, _) => Backup();
        _backup.Start();
        Activated += (_, _) => Dispatcher.BeginInvoke(CheckFile, DispatcherPriority.Background);
        Closing += (_, e) =>
        {
            if (!ConfirmLeave())
            {
                e.Cancel = true;
                return;
            }
            _backup.Stop();
            _recovery.Dispose();
            SettingsStore.Save(_settings);
        };
        Drop += OnDrop;

        ShowStart();
        Loaded += (_, _) =>
        {
            if (!OfferRecovery() && file != null) Open(Path.GetFullPath(file));
        };
    }

    private void ShowStart()
    {
        _mapOpen = false;
        _start.Refresh();
        Host.Content = _start;
        UpdateTitle();
    }

    private void ShowSettings(string? category)
    {
        _editor.CommitEdit();
        Host.Content = _properties;
        _properties.Open(_mapOpen, category);
    }

    private void ShowEditor()
    {
        _mapOpen = true;
        Host.Content = _editor;
        UpdateTitle();
        Dispatcher.BeginInvoke(_editor.ShowMap, DispatcherPriority.Loaded);
    }

    private void UpdateTitle() =>
        Title = _mapOpen ? $"{_workspace.Name}{(_workspace.IsDirty ? "*" : "")} – BullBrainDump" : "BullBrainDump";

    // ---------- Öffnen und Speichern ----------

    private void NewMap()
    {
        if (_mapOpen && !ConfirmLeave()) return;
        _workspace.New(_settings.DefaultCategories, _settings.DefaultAttributes);
        _backedUp = _workspace.Version;
        ShowEditor();
    }

    private void AskAndOpen()
    {
        if (_mapOpen && !ConfirmLeave()) return;
        string? folder = Path.GetDirectoryName(_settings.Recent.FirstOrDefault() ?? "");
        var dialog = new OpenFileDialog
        {
            Title = "Karte öffnen",
            Filter = FileFilter,
            InitialDirectory = Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dialog.ShowDialog(this) == true) Open(dialog.FileName);
    }

    private void Open(string path)
    {
        try
        {
            _workspace.Open(path);
        }
        catch (OpmlException e)
        {
            Warn(e.Message);
            if (!_mapOpen) ShowStart();
            return;
        }
        _backedUp = _workspace.Version;
        _recovery.Clear();
        _settings.AddRecent(path);
        SettingsStore.Save(_settings);
        ShowEditor();
    }

    private bool Save()
    {
        if (!_mapOpen) return true;
        CommitFields();
        if (_workspace.FilePath == null) return SaveAs();
        if (_workspace.FileChangedOutside())
        {
            switch (Ask($"„{_workspace.Name}“ wurde inzwischen von einem anderen Programm geändert.\n\n"
                        + "Ja: mit deiner Fassung überschreiben (der andere Stand wird aufgehoben)\n"
                        + "Nein: deine Fassung unter einem neuen Namen speichern", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning))
            {
                case MessageBoxResult.Yes: break;
                case MessageBoxResult.No: return SaveAs();
                default: return false;
            }
        }
        return Write(_workspace.FilePath);
    }

    private bool SaveAs()
    {
        if (!_mapOpen) return true;
        _editor.CommitEdit();
        string suggestion = _workspace.FilePath != null ? _workspace.Name : _workspace.Document.Roots[0].Text;
        foreach (char c in Path.GetInvalidFileNameChars()) suggestion = suggestion.Replace(c, ' ');
        var dialog = new SaveFileDialog
        {
            Title = "Karte speichern",
            Filter = FileFilter,
            DefaultExt = ".opml",
            FileName = suggestion.Trim(),
            InitialDirectory = Path.GetDirectoryName(_workspace.FilePath ?? _settings.Recent.FirstOrDefault() ?? "") is string f && Directory.Exists(f)
                ? f : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        return dialog.ShowDialog(this) == true && Write(dialog.FileName);
    }

    /// <summary>Übernimmt, was gerade noch in einem Feld steht.</summary>
    private void CommitFields()
    {
        _editor.CommitEdit();
        if (ReferenceEquals(Host.Content, _properties)) Keyboard.ClearFocus();
    }

    private bool Write(string path)
    {
        _recovery.KeepOldVersion(path);
        try
        {
            _workspace.Save(path);
        }
        catch (OpmlException e)
        {
            Warn(e.Message);
            return false;
        }
        _recovery.Clear();
        _backedUp = _workspace.Version;
        _settings.AddRecent(path);
        SettingsStore.Save(_settings);
        return true;
    }

    /// <summary>Fragt bei ungespeicherten Änderungen nach. Liefert false, wenn der Benutzer doch bleiben will.</summary>
    private bool ConfirmLeave()
    {
        if (!_mapOpen) return true;
        CommitFields();
        if (!_workspace.IsDirty) return true;
        switch (Ask($"Änderungen an „{_workspace.Name}“ speichern?", MessageBoxButton.YesNoCancel, MessageBoxImage.Question))
        {
            case MessageBoxResult.Yes:
                return Save();
            case MessageBoxResult.No:
                _recovery.Clear();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Beim Zurückkehren ins Fenster: Hat OneDrive oder ein anderes Programm die Datei geändert?</summary>
    private void CheckFile()
    {
        if (_asking || !_mapOpen || !_workspace.FileChangedOutside()) return;
        string question = $"„{_workspace.Name}“ wurde außerhalb von BullBrainDump geändert. Neu laden?";
        if (_workspace.IsDirty) question += "\n\nDeine ungespeicherten Änderungen gehen dabei verloren. Mit „Nein“ behältst du deine Fassung.";
        if (Ask(question, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes) Open(_workspace.FilePath!);
        else
        {
            _recovery.KeepOldVersion(_workspace.FilePath!); // den fremden Stand aufheben, bevor er später überschrieben wird
            try
            {
                _workspace.KeepOwnVersion();
            }
            catch (OpmlException e)
            {
                Warn(e.Message);
            }
        }
    }

    // ---------- Automatische Sicherung ----------

    private void Backup()
    {
        if (!_mapOpen || !_workspace.IsDirty || _backedUp == _workspace.Version) return;
        _recovery.Write(_workspace);
        _backedUp = _workspace.Version;
    }

    /// <summary>Bietet nach einem Absturz die Sicherung an. Liefert true, wenn sie geöffnet wurde.</summary>
    private bool OfferRecovery()
    {
        List<RecoveredMap> leftovers = _recovery.FindLeftovers();
        foreach (RecoveredMap map in leftovers)
        {
            string name = map.OriginalPath != null ? Path.GetFileNameWithoutExtension(map.OriginalPath) : "Neue Karte";
            MessageBoxResult answer = Ask($"BullBrainDump wurde nicht normal beendet.\n\nUngespeicherte Fassung von „{name}“ vom {map.Time:dd.MM.yyyy HH:mm} wiederherstellen?\n\n"
                + "Nein löscht diese Sicherung, Abbrechen fragt beim nächsten Start wieder.", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel) continue;
            if (answer == MessageBoxResult.No)
            {
                Recovery.Delete(map);
                continue;
            }
            try
            {
                _workspace.Restore(OpmlFile.Read(File.ReadAllBytes(map.File)), map.OriginalPath,
                    map.FileHash != null ? Convert.FromHexString(map.FileHash) : null);
            }
            catch (Exception e) when (e is OpmlException or IOException or UnauthorizedAccessException or FormatException)
            {
                Warn("Die Sicherung ließ sich nicht lesen: " + e.Message);
                continue;
            }
            ShowEditor();
            _recovery.Write(_workspace); // erst neu sichern, dann die alte löschen
            _backedUp = _workspace.Version;
            Recovery.Delete(map);
            return true;
        }
        return false;
    }

    // ---------- Fenster ----------

    private MessageBoxResult Ask(string text, MessageBoxButton buttons, MessageBoxImage image)
    {
        _asking = true;
        try
        {
            return MessageBox.Show(this, text, "BullBrainDump", buttons, image);
        }
        finally
        {
            // Erst nach dem Aktivieren des Fensters wieder prüfen, sonst käme sofort die nächste Frage
            Dispatcher.BeginInvoke(() => _asking = false, DispatcherPriority.ApplicationIdle);
        }
    }

    private void Warn(string text) => Ask(text, MessageBoxButton.OK, MessageBoxImage.Warning);

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files) return;
        e.Handled = true;
        if (!_mapOpen || ConfirmLeave()) Open(files[0]);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return;
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        switch (e.Key)
        {
            case Key.S when shift: SaveAs(); break;
            case Key.S: Save(); break;
            case Key.O: AskAndOpen(); break;
            case Key.N: NewMap(); break;
            default: return;
        }
        e.Handled = true;
    }
}
