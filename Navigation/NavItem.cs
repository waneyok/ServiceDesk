using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace ServiceDesk.Navigation
{
    /// <summary>Пункт левого навигационного меню.</summary>
    public class NavItem : INotifyPropertyChanged
    {
        private bool _isSelected;

        public string Key { get; set; }
        public string Title { get; set; }
        public string IconKey { get; set; }
        public string BadgeText { get; set; }
        public bool ShowBadge { get; set; }
        public bool IsVisible { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string name = null)
        {
            var h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(name));
        }
    }
}
