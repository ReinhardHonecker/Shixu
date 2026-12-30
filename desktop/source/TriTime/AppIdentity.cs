namespace TriTime
{
    // Display identity is separate from legacy storage/mutex identifiers so upgrades keep data.
    internal static class AppIdentity
    {
        internal const string Name = "时序";
#if SHIXU_SHAREABLE
        internal const string MainTitle = "时序 · 每日工作台（通用版）";
        internal const string WidgetTitle = "时序 · 桌面组件（通用版）";
        internal const string ConverterTitle = "时序 · 时区换算（通用版）";
#else
        internal const string MainTitle = "时序 · 每日工作台";
        internal const string WidgetTitle = "时序 · 桌面组件";
        internal const string ConverterTitle = "时序 · 时区换算";
#endif
    }
}
