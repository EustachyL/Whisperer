namespace Whisperer
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var window = new Window(new AppShell())
            {
                Title = "Whisperer – Voice RPG"
            };

#if WINDOWS
            // Set a comfortable desktop window size centered-ish.
            // On mobile platforms these properties are ignored by the OS.
            window.Width  = 580;
            window.Height = 920;
            window.MinimumWidth  = 400;
            window.MinimumHeight = 600;
#endif
            return window;
        }
    }
}
