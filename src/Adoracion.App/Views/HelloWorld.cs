using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Adoracion.App.Views
{
    public partial class HelloWorld : Window
    {
        public HelloWorld()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }
    }
}