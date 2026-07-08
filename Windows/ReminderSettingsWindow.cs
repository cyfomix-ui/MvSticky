using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using MvSticky.Models;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class ReminderSettingsWindow : Window
{
    private readonly StickyNote _note;
    private readonly RadioButton _oneTimeRadio;
    private readonly RadioButton _dailyRadio;
    private readonly RadioButton _hourlyRadio;
    private readonly RadioButton _timerRadio;
    private readonly DatePicker _datePicker;
    private readonly TextBox _oneTimeTimeBox;
    private readonly TextBox _dailyTimeBox;
    private readonly TextBox _hourlyMinuteBox;
    private readonly TextBox _activeStartBox;
    private readonly TextBox _activeEndBox;
    private readonly TextBox _timerMinutesBox;
    private readonly CheckBox _enabledBox;
    private readonly CheckBox _soundEnabledBox;
    private readonly TextBox _soundPathBox;

    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(24, 24, 28));
    private static readonly Brush MainForeground = new SolidColorBrush(Color.FromRgb(238, 238, 242));
    private static readonly Brush SubForeground = new SolidColorBrush(Color.FromRgb(180, 184, 198));
    private static readonly Brush InputBackground = new SolidColorBrush(Color.FromRgb(18, 19, 24));
    private static readonly Brush PanelBorder = new SolidColorBrush(Color.FromRgb(86, 88, 104));

    public ReminderSettingsWindow(StickyNote note)
    {
        _note = note;

        Title = "時刻指定アラーム";
        Width = 520;
        Height = 520;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = WindowBackground;
        Foreground = MainForeground;

        var root = new StackPanel
        {
            Margin = new Thickness(16),
            Background = WindowBackground
        };

        _enabledBox = new CheckBox
        {
            Content = "アラームを有効にする",
            Foreground = MainForeground,
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            IsChecked = _note.ReminderEnabled,
            Margin = new Thickness(0, 0, 0, 14)
        };
        root.Children.Add(_enabledBox);

        _oneTimeRadio = CreateRadio("ワンタイム", IsMode("OneTime"));
        root.Children.Add(_oneTimeRadio);

        var oneTimePanel = CreateIndentedHorizontalPanel();
        _datePicker = new DatePicker
        {
            Width = 150,
            SelectedDate = _note.ReminderAt?.Date ?? DateTime.Today
        };
        AttachDateWheel(_datePicker);
        _oneTimeTimeBox = CreateInputBox((_note.ReminderAt ?? DateTime.Now.AddMinutes(5)).ToString("HH:mm", CultureInfo.InvariantCulture), width: 70);
        _oneTimeTimeBox.Margin = new Thickness(8, 0, 0, 0);
        AttachTimeWheel(_oneTimeTimeBox);
        oneTimePanel.Children.Add(_datePicker);
        oneTimePanel.Children.Add(_oneTimeTimeBox);
        oneTimePanel.Children.Add(CreateHint("  例 09:30"));
        root.Children.Add(oneTimePanel);

        _dailyRadio = CreateRadio("毎日定刻", IsMode("Daily"));
        root.Children.Add(_dailyRadio);

        var dailyPanel = CreateIndentedHorizontalPanel();
        _dailyTimeBox = CreateInputBox(string.IsNullOrWhiteSpace(_note.ReminderDailyTime) ? "09:00" : _note.ReminderDailyTime, width: 70);
        AttachTimeWheel(_dailyTimeBox);
        dailyPanel.Children.Add(_dailyTimeBox);
        dailyPanel.Children.Add(CreateHint("  毎日この時刻に点滅"));
        root.Children.Add(dailyPanel);

        _hourlyRadio = CreateRadio("時刻定刻", IsMode("HourlyMinute"));
        root.Children.Add(_hourlyRadio);

        var hourlyPanel = CreateIndentedHorizontalPanel();
        _hourlyMinuteBox = CreateInputBox(Math.Clamp(_note.ReminderHourlyMinute, 0, 59).ToString(CultureInfo.InvariantCulture), width: 50);
        AttachIntegerWheel(_hourlyMinuteBox, 0, 59, wrap: true);
        _activeStartBox = CreateInputBox(string.IsNullOrWhiteSpace(_note.ReminderActiveStartTime) ? "09:00" : _note.ReminderActiveStartTime, width: 70);
        AttachTimeWheel(_activeStartBox);
        _activeEndBox = CreateInputBox(string.IsNullOrWhiteSpace(_note.ReminderActiveEndTime) ? "18:00" : _note.ReminderActiveEndTime, width: 70);
        AttachTimeWheel(_activeEndBox);
        hourlyPanel.Children.Add(CreateHint("毎時 "));
        hourlyPanel.Children.Add(_hourlyMinuteBox);
        hourlyPanel.Children.Add(CreateHint(" 分 / 時間帯 "));
        hourlyPanel.Children.Add(_activeStartBox);
        hourlyPanel.Children.Add(CreateHint(" ～ "));
        hourlyPanel.Children.Add(_activeEndBox);
        root.Children.Add(hourlyPanel);

        _timerRadio = CreateRadio("タイマー", IsMode("Timer"));
        root.Children.Add(_timerRadio);

        var timerPanel = CreateIndentedHorizontalPanel();
        _timerMinutesBox = CreateInputBox(Math.Max(1, _note.ReminderTimerMinutes).ToString(CultureInfo.InvariantCulture), width: 70);
        AttachIntegerWheel(_timerMinutesBox, 1, 1440, wrap: false);
        timerPanel.Children.Add(_timerMinutesBox);
        timerPanel.Children.Add(CreateHint(" 分後に点滅"));
        root.Children.Add(timerPanel);

        _soundEnabledBox = new CheckBox
        {
            Content = "音を鳴らす",
            Foreground = MainForeground,
            IsChecked = _note.ReminderSoundEnabled,
            Margin = new Thickness(0, 8, 0, 6)
        };
        root.Children.Add(_soundEnabledBox);

        var soundPanel = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 16)
        };
        var browse = CreateButton("参照", width: 70);
        browse.Margin = new Thickness(8, 0, 0, 0);
        browse.Click += (_, _) => BrowseSound();
        DockPanel.SetDock(browse, Dock.Right);
        soundPanel.Children.Add(browse);

        _soundPathBox = CreateInputBox(_note.ReminderSoundPath, width: double.NaN);
        _soundPathBox.ToolTip = "空ならWindowsのデフォルト音。wav / mp3 / wma / m4aなどを指定できます。";
        soundPanel.Children.Add(_soundPathBox);
        root.Children.Add(soundPanel);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var test = CreateButton("テスト点滅", width: 90);
        test.Margin = new Thickness(0, 0, 8, 0);
        test.Click += (_, _) =>
        {
            DialogResult = null;
            SaveToNote(validate: false);
            Tag = "Test";
            Close();
        };

        var ok = CreateButton("OK", width: 80);
        ok.Margin = new Thickness(0, 0, 8, 0);
        ok.Click += (_, _) =>
        {
            if (!SaveToNote(validate: true))
            {
                return;
            }

            DialogResult = true;
            Close();
        };

        var cancel = CreateButton("キャンセル", width: 90);
        cancel.Click += (_, _) =>
        {
            DialogResult = false;
            Close();
        };

        buttons.Children.Add(test);
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        root.Children.Add(buttons);

        Content = root;
        UiText.ApplyToWindow(this);
    }

    private bool IsMode(string mode)
    {
        return string.Equals(_note.ReminderMode, mode, StringComparison.OrdinalIgnoreCase) ||
               (mode == "OneTime" && string.IsNullOrWhiteSpace(_note.ReminderMode));
    }

    private static RadioButton CreateRadio(string text, bool isChecked)
    {
        return new RadioButton
        {
            Content = UiText.Translate(text),
            Foreground = MainForeground,
            IsChecked = isChecked,
            Margin = new Thickness(0, 0, 0, 6)
        };
    }

    private static StackPanel CreateIndentedHorizontalPanel()
    {
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(24, 0, 0, 12)
        };
    }

    private static TextBlock CreateHint(string text)
    {
        return new TextBlock
        {
            Text = text,
            Foreground = SubForeground,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.9
        };
    }

    private static TextBox CreateInputBox(string text, double width)
    {
        return new TextBox
        {
            Width = width,
            Text = text,
            Background = InputBackground,
            Foreground = MainForeground,
            BorderBrush = PanelBorder,
            CaretBrush = MainForeground
        };
    }

    private static Button CreateButton(string text, double width)
    {
        return new Button
        {
            Content = UiText.Translate(text),
            Width = width,
            Height = 30,
            Background = new SolidColorBrush(Color.FromRgb(38, 40, 48)),
            Foreground = MainForeground,
            BorderBrush = PanelBorder
        };
    }

    private void AttachDateWheel(DatePicker picker)
    {
        picker.PreviewMouseWheel += (_, e) =>
        {
            var step = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? 7 : 1;
            picker.SelectedDate = (picker.SelectedDate ?? DateTime.Today).AddDays(e.Delta > 0 ? step : -step);
            e.Handled = true;
        };
    }

    private void AttachTimeWheel(TextBox box)
    {
        box.PreviewMouseWheel += (_, e) =>
        {
            var step = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? 10 : 1;
            if (!TryParseTime(box.Text, out var time))
            {
                time = TimeSpan.Zero;
            }

            var minutes = (int)Math.Round(time.TotalMinutes) + (e.Delta > 0 ? step : -step);
            minutes %= 24 * 60;
            if (minutes < 0)
            {
                minutes += 24 * 60;
            }

            box.Text = TimeSpan.FromMinutes(minutes).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            box.CaretIndex = box.Text.Length;
            e.Handled = true;
        };
    }

    private void AttachIntegerWheel(TextBox box, int min, int max, bool wrap)
    {
        box.PreviewMouseWheel += (_, e) =>
        {
            var step = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? 10 : 1;
            if (!int.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                value = min;
            }

            value += e.Delta > 0 ? step : -step;

            if (wrap)
            {
                var range = max - min + 1;
                value = ((value - min) % range + range) % range + min;
            }
            else
            {
                value = Math.Clamp(value, min, max);
            }

            box.Text = value.ToString(CultureInfo.InvariantCulture);
            box.CaretIndex = box.Text.Length;
            e.Handled = true;
        };
    }

    private void BrowseSound()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Audio files (*.wav;*.mp3;*.wma;*.m4a;*.aac)|*.wav;*.mp3;*.wma;*.m4a;*.aac|WAV files (*.wav)|*.wav|MP3 files (*.mp3)|*.mp3|All files (*.*)|*.*",
            Title = "アラーム音を選択"
        };

        if (dialog.ShowDialog(this) == true)
        {
            _soundPathBox.Text = dialog.FileName;
        }
    }

    private bool SaveToNote(bool validate)
    {
        _note.ReminderEnabled = _enabledBox.IsChecked == true;
        _note.ReminderSoundEnabled = _soundEnabledBox.IsChecked == true;
        _note.ReminderSoundPath = _soundPathBox.Text?.Trim() ?? string.Empty;

        if (_timerRadio.IsChecked == true)
        {
            if (!int.TryParse(_timerMinutesBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes) ||
                minutes < 1)
            {
                if (validate)
                {
                    MessageBox.Show(this, UiText.T("タイマーは1分以上の数値で入力してください。", "Enter a timer value of at least 1 minute."), "MvSticky");
                    return false;
                }

                minutes = 10;
            }

            _note.ReminderMode = "Timer";
            _note.ReminderTimerMinutes = minutes;
            _note.ReminderAt = DateTime.Now.AddMinutes(minutes);
            _note.ReminderLastFiredAt = null;
            return true;
        }

        if (_hourlyRadio.IsChecked == true)
        {
            if (!int.TryParse(_hourlyMinuteBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var minute) ||
                minute is < 0 or > 59)
            {
                if (validate)
                {
                    MessageBox.Show(this, UiText.T("時刻定刻のアラーム分は 0 ～ 59 で入力してください。", "Enter an hourly alarm minute from 0 to 59."), "MvSticky");
                    return false;
                }

                minute = 0;
            }

            if (!TryParseTime(_activeStartBox.Text, out var start) ||
                !TryParseTime(_activeEndBox.Text, out var end))
            {
                if (validate)
                {
                    MessageBox.Show(this, UiText.T("時間帯は HH:mm 形式で入力してください。", "Enter the time range in HH:mm format."), "MvSticky");
                    return false;
                }

                start = new TimeSpan(9, 0, 0);
                end = new TimeSpan(18, 0, 0);
            }

            _note.ReminderMode = "HourlyMinute";
            _note.ReminderHourlyMinute = minute;
            _note.ReminderActiveStartTime = start.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            _note.ReminderActiveEndTime = end.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            return true;
        }

        if (_dailyRadio.IsChecked == true)
        {
            if (!TryParseTime(_dailyTimeBox.Text, out var dailyTime))
            {
                if (validate)
                {
                    MessageBox.Show(this, UiText.T("毎日定刻の時刻は HH:mm 形式で入力してください。", "Enter the daily time in HH:mm format."), "MvSticky");
                    return false;
                }

                dailyTime = new TimeSpan(9, 0, 0);
            }

            _note.ReminderMode = "Daily";
            _note.ReminderDailyTime = dailyTime.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            return true;
        }

        var date = _datePicker.SelectedDate ?? DateTime.Today;
        if (!TryParseTime(_oneTimeTimeBox.Text, out var time))
        {
            if (validate)
            {
                MessageBox.Show(this, UiText.T("ワンタイム時刻は HH:mm 形式で入力してください。", "Enter the one-time alarm time in HH:mm format."), "MvSticky");
                return false;
            }

            time = DateTime.Now.AddMinutes(5).TimeOfDay;
        }

        _note.ReminderMode = "OneTime";
        _note.ReminderAt = date.Date + time;
        return true;
    }

    private static bool TryParseTime(string text, out TimeSpan time)
    {
        return TimeSpan.TryParse(text.Trim(), CultureInfo.InvariantCulture, out time);
    }
}
