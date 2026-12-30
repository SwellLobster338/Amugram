#include "pch.h"
#include "TelegramMiniAppProxy.h"

using namespace Unigram::Native;

TelegramMiniAppProxy::TelegramMiniAppProxy(TelegramMiniAppProxyDelegate^ callback)
{
    _callback = callback;
}

void TelegramMiniAppProxy::PostEvent(::Platform::String^ eventName, ::Platform::String^ eventData)
{
    if (_callback != nullptr && eventName != nullptr && eventName->Length() <= 128 &&
        (eventData == nullptr || eventData->Length() <= 16384))
    {
        _callback(eventName, eventData == nullptr ? L"" : eventData);
    }
}
