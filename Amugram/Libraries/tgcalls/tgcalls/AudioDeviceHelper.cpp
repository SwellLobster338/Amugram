#include "AudioDeviceHelper.h"

#include "modules/audio_device/include/audio_device.h"
#include "rtc_base/logging.h"

#include <mutex>
#include <sstream>

namespace tgcalls {
namespace {

std::mutex g_w10mMicDebugMutex;
std::string g_w10mMicDebug;

void W10MMicDebug(const std::string &line) {
	{
		std::lock_guard<std::mutex> lock(g_w10mMicDebugMutex);
		if (g_w10mMicDebug.size() > 8192) {
			g_w10mMicDebug.erase(0, g_w10mMicDebug.size() - 4096);
		}
		g_w10mMicDebug += line;
		g_w10mMicDebug += "\n";
	}
	RTC_LOG(LS_INFO) << line;
}


bool SkipDefaultDevice(const char *name) {
	const auto utfName = std::string(name);
#ifdef WEBRTC_WIN
	return (utfName.rfind("Default - ", 0) == 0)
		|| (utfName.rfind("Communication - ", 0) == 0);
#elif defined WEBRTC_MAC
	return (utfName.rfind("default (", 0) == 0)
		&& (utfName.find(")", utfName.size() - 1) == utfName.size() - 1);
#else
	return false;
#endif // WEBRTC_WIN || WEBRTC_MAC
}

} // namespace

void SetAudioInputDeviceById(webrtc::AudioDeviceModule *adm, const std::string &id) {
	if (!adm) {
		W10MMicDebug("W10M mic: AudioDeviceModule is null.");
		return;
	}

	// Keep the original tgcalls ownership model:
	// this helper only switches the device. WebRTC/VoiceEngine owns when capture
	// is initialized and started. Forcing InitRecording/StartRecording here
	// runs before beginSignaling() in InstanceV2Impl and can stall signaling,
	// while also starting capture before AudioTransport is fully wired.
	const auto wasRecording = adm->Recording() || adm->RecordingIsInitialized();

	{
		std::ostringstream ss;
		ss << "W10M mic: select-only id='" << id
			<< "', wasRecording=" << (wasRecording ? 1 : 0)
			<< ", Recording=" << (adm->Recording() ? 1 : 0)
			<< ", Initialized=" << (adm->RecordingIsInitialized() ? 1 : 0) << ".";
		W10MMicDebug(ss.str());
	}

	if (wasRecording) {
		const auto stopResult = adm->StopRecording();
		W10MMicDebug("W10M mic: StopRecording for device switch -> " + std::to_string(stopResult) + ".");
	}

	auto specific = false;

	const auto selectFallback = [&] {
#if defined(TGCALLS_W10M_AUDIO_ONLY)
		// Lumia/W10M may not map the desktop communication-default role
		// reliably. Prefer the first physical recording endpoint.
		const auto count = adm->RecordingDevices();
		W10MMicDebug("W10M mic: RecordingDevices -> " + std::to_string(count) + ".");
		if (count > 0) {
			const auto result = adm->SetRecordingDevice(static_cast<uint16_t>(0));
			W10MMicDebug("W10M mic: SetRecordingDevice(0) -> " + std::to_string(result) + ".");
			if (result == 0) {
				specific = true;
			}
		}
#endif
		if (!specific) {
			auto result = adm->SetRecordingDevice(webrtc::AudioDeviceModule::kDefaultCommunicationDevice);
			if (result == 0) {
				W10MMicDebug("W10M mic: SetRecordingDevice(kDefaultCommunicationDevice) success.");
				specific = true;
			} else {
				W10MMicDebug("W10M mic: SetRecordingDevice(kDefaultCommunicationDevice) failed: "
					+ std::to_string(result) + ". Trying kDefaultDevice.");
				result = adm->SetRecordingDevice(webrtc::AudioDeviceModule::kDefaultDevice);
				if (result == 0) {
					W10MMicDebug("W10M mic: SetRecordingDevice(kDefaultDevice) success.");
					specific = true;
				} else {
					W10MMicDebug("W10M mic: SetRecordingDevice(kDefaultDevice) failed: "
						+ std::to_string(result) + ".");
				}
			}
		}
	};

	const auto finish = [&] {
		if (!specific) {
			selectFallback();
		}

		// Only resume capture when this helper was called for a genuine device
		// switch while recording was already active. Never start recording here
		// during initial call startup.
		if (wasRecording) {
			const auto initResult = adm->InitRecording();
			W10MMicDebug("W10M mic: resume InitRecording -> " + std::to_string(initResult) + ".");
			if (initResult == 0) {
				const auto startResult = adm->StartRecording();
				W10MMicDebug("W10M mic: resume StartRecording -> " + std::to_string(startResult) + ".");
			}
		} else {
			W10MMicDebug("W10M mic: startup selection complete; WebRTC owns capture start.");
		}
	};

	if (id == "default" || id.empty()) {
		return finish();
	}

#ifdef TGCALLS_UWP_DESKTOP
	const auto result = adm->SetRecordingDevice(id);
	if (result != 0) {
		RTC_LOG(LS_ERROR) << "setAudioInputDevice(" << id << ") failed: " << result << ".";
	} else {
		RTC_LOG(LS_INFO) << "setAudioInputDevice(" << id << ") success.";
		specific = true;
	}
	return finish();
#else // TGCALLS_UWP_DESKTOP
	const auto count = adm->RecordingDevices();
	if (count <= 0) {
		RTC_LOG(LS_ERROR) << "setAudioInputDevice(" << id
			<< "): Could not get recording devices count: " << count << ".";
		return finish();
	}

	int16_t order = !id.empty() && id[0] == '#'
		? static_cast<int16_t>(std::stoi(id.substr(1)))
		: -1;

	for (auto i = 0; i != count; ++i) {
		char name[webrtc::kAdmMaxDeviceNameSize + 1] = { 0 };
		char guid[webrtc::kAdmMaxGuidSize + 1] = { 0 };
		adm->RecordingDeviceName(i, name, guid);
		if ((!SkipDefaultDevice(name) && id == guid) || order == i) {
			const auto result = adm->SetRecordingDevice(i);
			if (result != 0) {
				RTC_LOG(LS_ERROR) << "setAudioInputDevice(" << id << ") name '"
					<< std::string(name) << "' failed: " << result << ".";
			} else {
				RTC_LOG(LS_INFO) << "setAudioInputDevice(" << id << ") name '"
					<< std::string(name) << "' success.";
				specific = true;
			}
			return finish();
		}
	}

	RTC_LOG(LS_ERROR) << "setAudioInputDevice(" << id << "): Could not find recording device.";
	return finish();
#endif // TGCALLS_UWP_DESKTOP
}


std::string GetAudioInputDebugInfo() {
	std::lock_guard<std::mutex> lock(g_w10mMicDebugMutex);
	return g_w10mMicDebug;
}

void SetAudioOutputDeviceById(webrtc::AudioDeviceModule *adm, const std::string &id) {
	if (!adm) {
		W10MMicDebug("W10M playout: AudioDeviceModule is null.");
		return;
	}

	const auto wasPlaying = adm->Playing() || adm->PlayoutIsInitialized();

	{
		std::ostringstream ss;
		ss << "W10M playout: select id='" << id
			<< "', wasPlaying=" << (wasPlaying ? 1 : 0)
			<< ", Playing=" << (adm->Playing() ? 1 : 0)
			<< ", Initialized=" << (adm->PlayoutIsInitialized() ? 1 : 0) << ".";
		W10MMicDebug(ss.str());
	}

	if (adm->Playing()) {
		const auto stopResult = adm->StopPlayout();
		W10MMicDebug("W10M playout: StopPlayout for device switch -> " + std::to_string(stopResult) + ".");
	}

	auto specific = false;

	const auto selectFallback = [&] {
#if defined(TGCALLS_W10M_AUDIO_ONLY)
		// Windows 10 Mobile does not always map the desktop
		// kDefaultCommunicationDevice role to the phone earpiece/speaker.
		// Match the working microphone strategy and prefer the first physical
		// playout endpoint.
		const auto count = adm->PlayoutDevices();
		W10MMicDebug("W10M playout: PlayoutDevices -> " + std::to_string(count) + ".");
		if (count > 0) {
			char name[webrtc::kAdmMaxDeviceNameSize + 1] = { 0 };
			char guid[webrtc::kAdmMaxGuidSize + 1] = { 0 };
			const auto nameResult = adm->PlayoutDeviceName(0, name, guid);
			W10MMicDebug(
				"W10M playout: PlayoutDeviceName(0) -> "
				+ std::to_string(nameResult)
				+ ", name='" + std::string(name)
				+ "', guid='" + std::string(guid) + "'.");
			const auto result = adm->SetPlayoutDevice(static_cast<uint16_t>(0));
			W10MMicDebug("W10M playout: SetPlayoutDevice(0) -> " + std::to_string(result) + ".");
			if (result == 0) {
				specific = true;
			}
		}
#endif
		if (!specific) {
			auto result = adm->SetPlayoutDevice(webrtc::AudioDeviceModule::kDefaultCommunicationDevice);
			if (result == 0) {
				W10MMicDebug("W10M playout: SetPlayoutDevice(kDefaultCommunicationDevice) success.");
				specific = true;
			} else {
				W10MMicDebug("W10M playout: SetPlayoutDevice(kDefaultCommunicationDevice) failed: "
					+ std::to_string(result) + ". Trying kDefaultDevice.");
				result = adm->SetPlayoutDevice(webrtc::AudioDeviceModule::kDefaultDevice);
				if (result == 0) {
					W10MMicDebug("W10M playout: SetPlayoutDevice(kDefaultDevice) success.");
					specific = true;
				} else {
					W10MMicDebug("W10M playout: SetPlayoutDevice(kDefaultDevice) failed: "
						+ std::to_string(result) + ".");
				}
			}
		}
	};

	const auto finish = [&] {
		if (!specific) {
			selectFallback();
		}

		// Preserve tgcalls' existing playout ownership here for now, but log
		// every transition. If StartPlayout succeeds and there is still no
		// remote audio, the next step is receive/AudioTransport timing rather
		// than another blind device change.
		bool available = false;
		const auto availableResult = adm->PlayoutIsAvailable(&available);
		W10MMicDebug(
			"W10M playout: PlayoutIsAvailable -> result="
			+ std::to_string(availableResult)
			+ ", available="
			+ std::to_string(available ? 1 : 0) + ".");

		const auto initResult = adm->InitPlayout();
		W10MMicDebug("W10M playout: InitPlayout -> " + std::to_string(initResult) + ".");
		if (initResult == 0) {
			const auto startResult = adm->StartPlayout();
			W10MMicDebug("W10M playout: StartPlayout -> " + std::to_string(startResult) + ".");
		}

		W10MMicDebug(
			"W10M playout: final Playing="
			+ std::to_string(adm->Playing() ? 1 : 0)
			+ ", Initialized="
			+ std::to_string(adm->PlayoutIsInitialized() ? 1 : 0) + ".");
	};

	if (id == "default" || id.empty()) {
		return finish();
	}

#ifdef TGCALLS_UWP_DESKTOP
	const auto result = adm->SetPlayoutDevice(id);
	if (result != 0) {
		RTC_LOG(LS_ERROR) << "setAudioOutputDevice(" << id << ") failed: " << result << ".";
	} else {
		RTC_LOG(LS_INFO) << "setAudioOutputDevice(" << id << ") success.";
		specific = true;
	}
	return finish();
#else // TGCALLS_UWP_DESKTOP
	const auto count = adm->PlayoutDevices();
	W10MMicDebug("W10M playout: explicit-id PlayoutDevices -> " + std::to_string(count) + ".");
	if (count <= 0) {
		RTC_LOG(LS_ERROR) << "setAudioOutputDevice(" << id << "): Could not get playout devices count: " << count << ".";
		return finish();
	}
	int16_t order = !id.empty() && id[0] == '#'
		? static_cast<int16_t>(std::stoi(id.substr(1)))
		: -1;
	for (auto i = 0; i != count; ++i) {
		char name[webrtc::kAdmMaxDeviceNameSize + 1] = { 0 };
		char guid[webrtc::kAdmMaxGuidSize + 1] = { 0 };
		adm->PlayoutDeviceName(i, name, guid);
		if ((!SkipDefaultDevice(name) && id == guid) || order == i) {
			const auto result = adm->SetPlayoutDevice(i);
			if (result != 0) {
				RTC_LOG(LS_ERROR) << "setAudioOutputDevice(" << id << ") name '" << std::string(name) << "' failed: " << result << ".";
			} else {
				RTC_LOG(LS_INFO) << "setAudioOutputDevice(" << id << ") name '" << std::string(name) << "' success.";
				specific = true;
				W10MMicDebug("W10M playout: explicit SetPlayoutDevice(" + std::to_string(i) + ") success.");
			}
			return finish();
		}
	}
	RTC_LOG(LS_ERROR) << "setAudioOutputDevice(" << id << "): Could not find playout device.";
	return finish();
#endif // TGCALLS_UWP_DESKTOP
}


} // namespace tgcalls
