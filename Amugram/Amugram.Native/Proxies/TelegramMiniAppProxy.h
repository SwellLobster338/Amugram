#pragma once

using namespace Platform;
using namespace Windows::Foundation::Metadata;

namespace Unigram
{
    namespace Native
    {
        public delegate void TelegramMiniAppProxyDelegate(String^ eventName, String^ eventData);

        [AllowForWeb]
        public ref class TelegramMiniAppProxy sealed
        {
        public:
            TelegramMiniAppProxy(TelegramMiniAppProxyDelegate^ callback);
            void PostEvent(String^ eventName, String^ eventData);
        private:
            TelegramMiniAppProxyDelegate^ _callback;
        };
    }
}
