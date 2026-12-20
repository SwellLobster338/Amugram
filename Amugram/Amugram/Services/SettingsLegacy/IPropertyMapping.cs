using System;

namespace Amugram.Services.SettingsLegacy
{
    public interface IPropertyMapping
    {
        IStoreConverter GetConverter(Type type);
    }
}