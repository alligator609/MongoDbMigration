using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MongoMigrationTool.Models
{
    public class DatabaseMappingItem : INotifyPropertyChanged
    {
        private string _sourceDbName = "";
        private string _targetDbName = "";
        private string _collections = "";

        public string SourceDbName
        {
            get => _sourceDbName;
            set { _sourceDbName = value; OnPropertyChanged(); }
        }

        public string TargetDbName
        {
            get => _targetDbName;
            set { _targetDbName = value; OnPropertyChanged(); }
        }

        public string Collections
        {
            get => _collections;
            set { _collections = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
