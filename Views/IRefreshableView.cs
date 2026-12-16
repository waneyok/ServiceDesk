namespace ServiceDesk.Views
{
    /// <summary>Раздел, умеющий перезагружать свои данные.</summary>
    public interface IRefreshableView
    {
        void Reload();
        bool NeedsRefresh { get; set; }
    }
}
