using Microsoft.Win32;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WoXDesktopPet.Models;
using WoXDesktopPet.Services;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace WoXDesktopPet;

public partial class MainWindow : Window
{
    private const double BaseWidth = 260;
    private const double BaseHeight = 320;
    private const double DragThreshold = 6;
    private static readonly TimeSpan ClickTimeLimit = TimeSpan.FromMilliseconds(550);
    private static readonly TimeSpan PettingCooldown = TimeSpan.FromSeconds(2.2);
    private static readonly TimeSpan ClickCooldown = TimeSpan.FromMilliseconds(450);

    private readonly Random _random = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly DeepSeekPetPlanner _planner = new();
    private readonly DispatcherTimer _actionTimer = new();
    private readonly DispatcherTimer _speechHideTimer = new();

    private Forms.NotifyIcon? _trayIcon;
    private AppSettings _settings = new();
    private bool _planning;
    private bool _isPointerDown;
    private bool _hasDragged;
    private bool _isHovering;
    private System.Windows.Point _pressCursorPosition;
    private double _pressWindowLeft;
    private double _pressWindowTop;
    private DateTime _pressStartedAtUtc;
    private DateTime _lastPettingAtUtc = DateTime.MinValue;
    private DateTime _lastClickAtUtc = DateTime.MinValue;

    public MainWindow()
    {
        InitializeComponent();
        ConfigureTimers();
        ConfigureTray();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _settings = _settingsStore.Load();
        ApplySettingsToWindow();
        ApplyPhoto();
        StartBreathingAnimation();
        Say("摸摸我，或者轻点一下试试。右键可以换照片。", TimeSpan.FromSeconds(5));
        _actionTimer.Start();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        SaveWindowState();
        _settingsStore.Save(_settings);
        _trayIcon?.Dispose();
    }

    private void ConfigureTimers()
    {
        _actionTimer.Interval = TimeSpan.FromSeconds(8);
        _actionTimer.Tick += (_, _) => PlayRandomAction();

        _speechHideTimer.Tick += (_, _) =>
        {
            _speechHideTimer.Stop();
            SpeechBubble.Visibility = Visibility.Collapsed;
        };
    }

    private void ConfigureTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("显示/隐藏", null, (_, _) => Dispatcher.Invoke(ToggleVisibility));
        menu.Items.Add("上传宠物照片...", null, (_, _) => Dispatcher.Invoke(ChoosePhoto));
        menu.Items.Add("DeepSeek 生成性格", null, (_, _) => Dispatcher.Invoke(() => _ = PlanWithDeepSeekAsync()));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => Dispatcher.Invoke(ExitApplication));

        _trayIcon = new Forms.NotifyIcon
        {
            Text = "WoX Desktop Pet",
            Icon = Drawing.SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };

        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(ToggleVisibility);
    }

    private void ApplySettingsToWindow()
    {
        _settings.Scale = Math.Clamp(_settings.Scale, 0.7, 1.8);
        Width = BaseWidth * _settings.Scale;
        Height = BaseHeight * _settings.Scale;
        ShellScaleTransform.ScaleX = _settings.Scale;
        ShellScaleTransform.ScaleY = _settings.Scale;

        if (_settings.Left.HasValue && _settings.Top.HasValue)
        {
            Left = _settings.Left.Value;
            Top = _settings.Top.Value;
        }
        else
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - Width - 48;
            Top = area.Bottom - Height - 48;
        }

        PetNameText.Text = string.IsNullOrWhiteSpace(_settings.PetName) ? "WoX" : _settings.PetName;
    }

    private void ApplyPhoto()
    {
        if (string.IsNullOrWhiteSpace(_settings.PhotoPath) || !File.Exists(_settings.PhotoPath))
        {
            PhotoPet.Visibility = Visibility.Collapsed;
            DefaultPet.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(_settings.PhotoPath, UriKind.Absolute);
            image.EndInit();
            image.Freeze();

            PetPhoto.Fill = new ImageBrush(image)
            {
                Stretch = Stretch.UniformToFill,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center
            };
            PhotoPet.Visibility = Visibility.Visible;
            DefaultPet.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            PhotoPet.Visibility = Visibility.Collapsed;
            DefaultPet.Visibility = Visibility.Visible;
            Say($"照片没读成功：{ex.Message}", TimeSpan.FromSeconds(5));
        }
    }

    private void SaveWindowState()
    {
        _settings.Left = Left;
        _settings.Top = Top;
        _settings.Scale = Math.Clamp(_settings.Scale, 0.7, 1.8);
    }

    private void OnPetMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        _isPointerDown = true;
        _hasDragged = false;
        _pressStartedAtUtc = DateTime.UtcNow;
        _pressCursorPosition = GetCursorScreenPositionInDips();
        _pressWindowLeft = Left;
        _pressWindowTop = Top;
        PetStage.CaptureMouse();
        e.Handled = true;
    }

    private void OnPetMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isPointerDown || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var cursor = GetCursorScreenPositionInDips();
        var deltaX = cursor.X - _pressCursorPosition.X;
        var deltaY = cursor.Y - _pressCursorPosition.Y;

        if (!_hasDragged && Math.Sqrt(deltaX * deltaX + deltaY * deltaY) < DragThreshold)
        {
            return;
        }

        _hasDragged = true;
        Left = _pressWindowLeft + deltaX;
        Top = _pressWindowTop + deltaY;
        e.Handled = true;
    }

    private void OnPetMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPointerDown)
        {
            return;
        }

        _isPointerDown = false;
        PetStage.ReleaseMouseCapture();

        var isQuickClick = !_hasDragged && DateTime.UtcNow - _pressStartedAtUtc <= ClickTimeLimit;
        if (isQuickClick)
        {
            PlayCuteClickAction();
        }
        else if (_hasDragged)
        {
            SaveWindowState();
            _settingsStore.Save(_settings);
        }

        e.Handled = true;
    }

    private void OnPetMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isHovering = true;
        if (DateTime.UtcNow - _lastPettingAtUtc < PettingCooldown)
        {
            return;
        }

        _lastPettingAtUtc = DateTime.UtcNow;
        PlayPettingAction();
    }

    private void OnPetMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isHovering = false;
        if (!_isPointerDown)
        {
            RestorePetPose();
        }
    }

    private void OnChoosePhotoClick(object sender, RoutedEventArgs e)
    {
        ChoosePhoto();
    }

    private void ChoosePhoto()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择宠物照片",
            Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp|所有文件|*.*",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _settings.PhotoPath = _settingsStore.ImportPhoto(dialog.FileName);
            ApplyPhoto();
            Say("照片收到。现在我先以轻量模式陪你，之后可以接真正的卡通生成。");
            _settingsStore.Save(_settings);
        }
        catch (Exception ex)
        {
            Say($"导入失败：{ex.Message}", TimeSpan.FromSeconds(5));
        }
    }

    private async void OnPlanWithDeepSeekClick(object sender, RoutedEventArgs e)
    {
        await PlanWithDeepSeekAsync();
    }

    private async Task PlanWithDeepSeekAsync()
    {
        if (_planning)
        {
            return;
        }

        _planning = true;
        Say("我在用 DeepSeek 想一个更像它的性格...");

        try
        {
            var plan = await _planner.CreatePlanAsync(
                _settings.PhotoPath,
                _settings.PetName,
                CancellationToken.None);

            _settings.PetName = plan.Name;
            _settings.Personality = plan.Personality;
            _settings.SpeechLines = plan.SpeechLines;
            _settings.PettingLines = plan.PettingLines;
            _settings.ClickLines = plan.ClickLines;
            _settings.ActionPreferences = plan.ActionPreferences.Count > 0
                ? plan.ActionPreferences
                : plan.ActionIdeas;
            _settings.ImagePrompt = plan.ImagePrompt;
            PetNameText.Text = plan.Name;
            _settingsStore.Save(_settings);

            Say(plan.Greeting, TimeSpan.FromSeconds(6));
        }
        catch (MissingApiKeyException)
        {
            Say("还没设置 DEEPSEEK_API_KEY。把 key 放进环境变量后重启应用就行。", TimeSpan.FromSeconds(6));
        }
        catch (Exception ex)
        {
            Say($"DeepSeek 暂时没接上：{ex.Message}", TimeSpan.FromSeconds(6));
        }
        finally
        {
            _planning = false;
        }
    }

    private void OnBiggerClick(object sender, RoutedEventArgs e)
    {
        ChangeScale(0.1);
    }

    private void OnSmallerClick(object sender, RoutedEventArgs e)
    {
        ChangeScale(-0.1);
    }

    private void ChangeScale(double delta)
    {
        _settings.Scale = Math.Clamp(Math.Round(_settings.Scale + delta, 2), 0.7, 1.8);
        ApplySettingsToWindow();
        SaveWindowState();
        _settingsStore.Save(_settings);
    }

    private void OnHideClick(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        ExitApplication();
    }

    private void ToggleVisibility()
    {
        if (IsVisible)
        {
            Hide();
            return;
        }

        Show();
        Activate();
    }

    private void ExitApplication()
    {
        Close();
        System.Windows.Application.Current.Shutdown();
    }

    private void PlayRandomAction()
    {
        if (_settings.ActionPreferences.Count > 0 && TryPlayPreferredAction())
        {
            MaybeSayRandomLine();
            return;
        }

        var action = _random.Next(0, 5);
        switch (action)
        {
            case 0:
                Jump();
                MaybeSayRandomLine();
                break;
            case 1:
                Wiggle();
                break;
            case 2:
                Blink();
                break;
            case 3:
                Nap();
                break;
            default:
                MaybeSayRandomLine();
                break;
        }
    }

    private bool TryPlayPreferredAction()
    {
        var preference = _settings.ActionPreferences[_random.Next(_settings.ActionPreferences.Count)]
            .Trim()
            .ToLowerInvariant();

        if (preference.Contains("jump") || preference.Contains("hop") || preference.Contains("跳"))
        {
            Jump();
            return true;
        }

        if (preference.Contains("wiggle") || preference.Contains("shake") || preference.Contains("摇"))
        {
            Wiggle();
            return true;
        }

        if (preference.Contains("blink") || preference.Contains("眨"))
        {
            Blink();
            return true;
        }

        if (preference.Contains("nap") || preference.Contains("sleep") || preference.Contains("睡"))
        {
            Nap();
            return true;
        }

        return false;
    }

    private void StartBreathingAnimation()
    {
        var breatheX = new DoubleAnimation
        {
            From = 0.985,
            To = 1.018,
            Duration = TimeSpan.FromSeconds(2.4),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        var breatheY = breatheX.Clone();
        breatheY.From = 1.0;
        breatheY.To = 1.028;

        BreathScaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, breatheX);
        BreathScaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, breatheY);
    }

    private void PlayPettingAction()
    {
        Blink();
        Squish(1.04, 0.96, TimeSpan.FromMilliseconds(220));
        SpawnParticles(7, preferHearts: true);
        SayFromList(
            _settings.PettingLines,
            new[]
            {
                "嗯...这里摸起来很舒服。",
                "再摸一下也不是不可以。",
                "我有在认真陪你。"
            },
            TimeSpan.FromSeconds(3.2));
    }

    private void PlayCuteClickAction()
    {
        if (DateTime.UtcNow - _lastClickAtUtc < ClickCooldown)
        {
            return;
        }

        _lastClickAtUtc = DateTime.UtcNow;
        var action = _random.Next(0, 4);
        switch (action)
        {
            case 0:
                Jump();
                break;
            case 1:
                Wiggle();
                break;
            case 2:
                Blink();
                Squish(1.08, 0.92, TimeSpan.FromMilliseconds(170));
                break;
            default:
                Jump();
                Wiggle();
                break;
        }

        SpawnParticles(10, preferHearts: _random.NextDouble() > 0.35);
        SayFromList(
            _settings.ClickLines,
            new[]
            {
                "嘿，我醒着呢。",
                "你点到我啦。",
                "今天也想被夸一下。"
            },
            TimeSpan.FromSeconds(3.4));
    }

    private void RestorePetPose()
    {
        if (_isHovering)
        {
            return;
        }

        var reset = new DoubleAnimation
        {
            To = 1,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut }
        };
        PetScaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, reset);
        PetScaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, reset.Clone());
    }

    private void Squish(double scaleX, double scaleY, TimeSpan duration)
    {
        var x = new DoubleAnimation
        {
            To = scaleX,
            Duration = duration,
            AutoReverse = true,
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.32 }
        };
        var y = x.Clone();
        y.To = scaleY;

        PetScaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, x);
        PetScaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, y);
    }

    private void SpawnParticles(int count, bool preferHearts)
    {
        for (var i = 0; i < count; i++)
        {
            var particle = new TextBlock
            {
                Text = preferHearts && _random.NextDouble() > 0.25 ? "♥" : "✦",
                FontSize = _random.Next(13, 22),
                FontWeight = FontWeights.Bold,
                Opacity = 0,
                Foreground = new SolidColorBrush(_random.NextDouble() > 0.5
                    ? System.Windows.Media.Color.FromRgb(255, 116, 154)
                    : System.Windows.Media.Color.FromRgb(99, 157, 255)),
                RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                RenderTransform = new TransformGroup
                {
                    Children =
                    {
                        new ScaleTransform(0.75, 0.75),
                        new RotateTransform(_random.Next(-18, 19))
                    }
                }
            };

            var startX = 94 + _random.NextDouble() * 32;
            var startY = 75 + _random.NextDouble() * 24;
            Canvas.SetLeft(particle, startX);
            Canvas.SetTop(particle, startY);
            ParticleCanvas.Children.Add(particle);

            var rise = new DoubleAnimation
            {
                From = startY,
                To = startY - _random.Next(38, 70),
                Duration = TimeSpan.FromMilliseconds(_random.Next(700, 1050)),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            var drift = new DoubleAnimation
            {
                From = startX,
                To = startX + _random.Next(-36, 37),
                Duration = rise.Duration
            };
            var fadeInOut = new DoubleAnimationUsingKeyFrames();
            fadeInOut.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            fadeInOut.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
            fadeInOut.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(rise.Duration.TimeSpan)));
            fadeInOut.Completed += (_, _) => ParticleCanvas.Children.Remove(particle);

            particle.BeginAnimation(OpacityProperty, fadeInOut);
            particle.BeginAnimation(Canvas.TopProperty, rise);
            particle.BeginAnimation(Canvas.LeftProperty, drift);
        }
    }

    private System.Windows.Point GetCursorScreenPositionInDips()
    {
        var cursor = Forms.Cursor.Position;
        var point = new System.Windows.Point(cursor.X, cursor.Y);
        var source = PresentationSource.FromVisual(this);
        return source?.CompositionTarget is null
            ? point
            : source.CompositionTarget.TransformFromDevice.Transform(point);
    }

    private void Jump()
    {
        var animation = new DoubleAnimation
        {
            From = 0,
            To = -26,
            Duration = TimeSpan.FromMilliseconds(180),
            AutoReverse = true,
            RepeatBehavior = new RepeatBehavior(2),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        animation.Completed += (_, _) =>
        {
            PetTranslateTransform.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, null);
            PetTranslateTransform.Y = 0;
        };
        PetTranslateTransform.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, animation);
    }

    private void Wiggle()
    {
        var animation = new DoubleAnimation
        {
            From = -7,
            To = 7,
            Duration = TimeSpan.FromMilliseconds(140),
            AutoReverse = true,
            RepeatBehavior = new RepeatBehavior(4),
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        animation.Completed += (_, _) =>
        {
            PetRotateTransform.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, null);
            PetRotateTransform.Angle = 0;
        };
        PetRotateTransform.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, animation);
    }

    private void Blink()
    {
        var eyeAnimation = new DoubleAnimation
        {
            From = 1,
            To = 0.08,
            Duration = TimeSpan.FromMilliseconds(90),
            AutoReverse = true,
            RepeatBehavior = new RepeatBehavior(2)
        };
        LeftEyeScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, eyeAnimation);
        RightEyeScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, eyeAnimation.Clone());

        var photoEyelidAnimation = new DoubleAnimation
        {
            From = 0,
            To = 0.82,
            Duration = TimeSpan.FromMilliseconds(90),
            AutoReverse = true,
            RepeatBehavior = new RepeatBehavior(2)
        };
        PhotoLeftEyelid.BeginAnimation(OpacityProperty, photoEyelidAnimation);
        PhotoRightEyelid.BeginAnimation(OpacityProperty, photoEyelidAnimation.Clone());

        var squash = new DoubleAnimation
        {
            From = 1,
            To = 0.97,
            Duration = TimeSpan.FromMilliseconds(120),
            AutoReverse = true
        };
        PetScaleTransform.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, squash);
    }

    private void Nap()
    {
        Say("Zzz... 我在后台也会很省电。", TimeSpan.FromSeconds(4));
        var animation = new DoubleAnimation
        {
            From = 1,
            To = 0.94,
            Duration = TimeSpan.FromMilliseconds(800),
            AutoReverse = true,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        PetScaleTransform.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, animation);
    }

    private void MaybeSayRandomLine()
    {
        var lines = _settings.SpeechLines.Count > 0
            ? _settings.SpeechLines
            : AppSettings.DefaultSpeechLines;

        Say(lines[_random.Next(lines.Count)]);
    }

    private void SayFromList(IReadOnlyList<string> primary, IReadOnlyList<string> fallback, TimeSpan duration)
    {
        var lines = primary.Count > 0 ? primary : fallback;
        Say(lines[_random.Next(lines.Count)], duration);
    }

    private void Say(string text)
    {
        Say(text, TimeSpan.FromSeconds(4));
    }

    private void Say(string text, TimeSpan duration)
    {
        SpeechText.Text = text;
        SpeechBubble.Visibility = Visibility.Visible;
        _speechHideTimer.Stop();
        _speechHideTimer.Interval = duration;
        _speechHideTimer.Start();
    }
}
