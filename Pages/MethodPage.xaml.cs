using GateChecker;
using GateChecker.Infrastructure;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GateChecker.Pages
{
    public partial class MethodPage : Page
    {
        private readonly DispatcherTimer _notificationTimer = new(){Interval = TimeSpan.FromSeconds(3.5)};

        public MethodPage(string selectedMethod = "2020", string selectedSulfurMethod = "53367")
        {
            InitializeComponent();

            M31371_20.IsChecked = selectedMethod == "2020";
            M31371_08.IsChecked = selectedMethod == "2008";

            M53367.IsChecked = selectedSulfurMethod == "53367";
            M34723.IsChecked = selectedSulfurMethod == "34723";

            UpdateHomePageButtons();
            UpdateMethodGroupsAvailability();

            _notificationTimer.Tick += (_, _) => HideSuccessNotification();
        }

        private void HomePageRadioButton_Checked(object sender, RoutedEventArgs e)
        {
            UpdateMethodGroupsAvailability();
        }

        private void UpdateMethodGroupsAvailability()
        {
            if (ComponentCompositionButton == null || SulfurCompositionButton == null)
                return;

            bool isComponentMode = ComponentCompositionButton.IsChecked == true;

            M31371_20.IsEnabled = isComponentMode;
            M31371_08.IsEnabled = isComponentMode;

            M53367.IsEnabled = !isComponentMode;
            M34723.IsEnabled = !isComponentMode;
        }

        private void ApplyMethodButton_Click(object sender, RoutedEventArgs e)
        {
            string selectedMethod = M31371_08.IsChecked == true
                ? "2008"
                : "2020";

            string selectedSulfurMethod = M34723.IsChecked == true
                ? "34723"
                : "53367";

            if (Window.GetWindow(this) is MainWindow mainWindow)
            {
                mainWindow.SetSelectedMethod(selectedMethod);
                mainWindow.SetSelectedSulfurMethod(selectedSulfurMethod);
            }

            // HOME PAGE
            bool isSulfur = SulfurCompositionButton.IsChecked == true;
            HomePageType selectedPage = isSulfur
                ? HomePageType.SulfurComposition
                : HomePageType.ComponentComposition;

            if (!HomePagePreference.Save(selectedPage))
            {
                string errorMessage = TryFindResource("Method_SaveError") as string
                    ?? "Не удалось сохранить настройки";

                MessageBox.Show(
                    errorMessage,
                    "GateChecker",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            // Берём ключ ГОСТа из словаря, чтобы "ГОСТ / GOST" тоже переводилось
            string gostResourceKey = isSulfur
                ? (selectedSulfurMethod == "34723" ? "Method_34723" : "Method_53367")
                : (selectedMethod == "2008" ? "Method_2008" : "Method_2020");

            string gostName = TryFindResource(gostResourceKey) as string ?? gostResourceKey;
            string successTemplate = TryFindResource("Method_SelectedSuccess") as string
                ?? "{0} успешно выбран";

            ShowSuccessNotification(string.Format(successTemplate, gostName));
        }

        private void UpdateHomePageButtons()
        {
            if (HomePagePreference.CurrentPage == HomePageType.SulfurComposition)
            {
                SulfurCompositionButton.IsChecked = true;
            }
            else
            {
                ComponentCompositionButton.IsChecked = true;
            }
        }

        private void ShowSuccessNotification(string message)
        {
            SuccessMessage.Text = message;

            SuccessNotification.BeginAnimation(UIElement.OpacityProperty, null);
            SuccessNotification.Opacity = 0;
            SuccessNotification.Visibility = Visibility.Visible;

            var fadeIn = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(250),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            };

            fadeIn.Completed += (_, _) =>
            {
                SuccessNotification.BeginAnimation(UIElement.OpacityProperty, null);
                SuccessNotification.Opacity = 1;
            };

            SuccessNotification.BeginAnimation(UIElement.OpacityProperty, fadeIn, HandoffBehavior.SnapshotAndReplace);

            _notificationTimer.Stop();
            _notificationTimer.Start();
        }

        private void HideSuccessNotification()
        {
            _notificationTimer.Stop();
            if (SuccessNotification.Visibility != Visibility.Visible)
                return;

            SuccessNotification.BeginAnimation(UIElement.OpacityProperty, null);
            SuccessNotification.SetCurrentValue(UIElement.OpacityProperty, SuccessNotification.Opacity);

            var fadeOut = new DoubleAnimation
            {
                To = 0,
                Duration = TimeSpan.FromMilliseconds(500),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
                FillBehavior = FillBehavior.HoldEnd
            };

            fadeOut.Completed += (_, _) =>
            {
                SuccessNotification.BeginAnimation(UIElement.OpacityProperty, null);
                SuccessNotification.Visibility = Visibility.Collapsed;
                SuccessNotification.Opacity = 1;
            };

            SuccessNotification.BeginAnimation(UIElement.OpacityProperty, fadeOut, HandoffBehavior.SnapshotAndReplace);
        }

        private void ApproveButton_MouseMove(object sender, MouseEventArgs e)
        {
            if (sender is not Button button) return;
            if (button.Template.FindName("RevealLayer", button) is not Border revealLayer) return;
            if (revealLayer.Background is not RadialGradientBrush brush) return;

            Point mousePosition = e.GetPosition(button);
            brush.Center = mousePosition;
            brush.GradientOrigin = mousePosition;
        }

        private void ApproveButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Button button) return;
            if (button.Template.FindName("PressFill", button) is not Border pressFill) return;

            Point mousePosition = e.GetPosition(button);

            double fillWidth = pressFill.Width;
            double fillHeight = pressFill.Height;

            pressFill.Margin = new Thickness(
                mousePosition.X - fillWidth / 2,
                mousePosition.Y - fillHeight / 2,
                0,
                0);
        }
    }
}
