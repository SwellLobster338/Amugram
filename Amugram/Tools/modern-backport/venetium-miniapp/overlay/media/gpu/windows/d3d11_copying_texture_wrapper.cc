// Copyright 2019 The Chromium Authors
// Use of this source code is governed by a BSD-style license that can be
// found in the LICENSE file.

#include "media/gpu/windows/d3d11_copying_texture_wrapper.h"

#if defined(VENETIUM_W10M)
#include <algorithm>

#include "base/logging.h"
#include "base/time/time.h"
#endif

#include "media/base/video_types.h"
#include "media/gpu/windows/d3d11_picture_buffer.h"
#include "ui/gfx/color_space.h"

#if defined(VENETIUM_W10M)
#if !defined(NDEBUG)
#include "base/command_line.h"

// Diagnostics are available only in debug builds.
static bool W10mDiagnostics() {
  static const bool on =
      base::CommandLine::ForCurrentProcess()->HasSwitch("vw-diagnostics");
  return on;
}
#else
static constexpr bool W10mDiagnostics() { return false; }
#endif
#endif

namespace media {

// TODO(tmathmeyer) What D3D11 Resources do we need to do the copying?
CopyingTexture2DWrapper::CopyingTexture2DWrapper(
    const gfx::Size& size,
    const gfx::ColorSpace& input_color_space,
    const gfx::ColorSpace& output_color_space,
    std::unique_ptr<Texture2DWrapper> output_wrapper,
    scoped_refptr<VideoProcessorProxy> processor,
    ComD3D11Texture2D output_texture)
    : size_(size),
      input_color_space_(input_color_space),
      output_color_space_(output_color_space),
      video_processor_(std::move(processor)),
      output_texture_wrapper_(std::move(output_wrapper)),
      output_texture_(std::move(output_texture)) {}

CopyingTexture2DWrapper::~CopyingTexture2DWrapper() = default;

// Copy path doesn't need to sync until calling VideoProcessorBlt.
D3D11Status CopyingTexture2DWrapper::BeginSharedImageAccess() {
  return D3D11Status::Codes::kOk;
}

#if defined(VENETIUM_W10M) && !defined(NDEBUG)
namespace {
// Windows 10 Mobile: what the copies cost, said every 300 frames.
struct W10mCopyCounts {
  int frames = 0;
  int views_made = 0;
  int64_t blt_us = 0;
  int64_t worst_blt_us = 0;
};

W10mCopyCounts& W10mCopies() {
  static W10mCopyCounts counts;
  return counts;
}
}  // namespace
#endif

D3D11Status CopyingTexture2DWrapper::ProcessTexture(
    scoped_refptr<gpu::ClientSharedImage>& shared_image_dest) {
  // Acquire keyed mutex for VideoProcessorBlt ops.
  D3D11Status status = output_texture_wrapper_->BeginSharedImageAccess();
  if (!status.is_ok()) {
    return status;
  }
#if defined(VENETIUM_W10M)
  // The views once per picture, not per frame: a phone's driver makes each
  // anew. Made again if a Blt with them fails.
  for (int attempt = 0; attempt < 2; ++attempt) {
    if (!output_view_ || !input_view_) {
      D3D11_VIDEO_PROCESSOR_OUTPUT_VIEW_DESC output_desc = {
          D3D11_VPOV_DIMENSION_TEXTURE2D};
      output_desc.Texture2D.MipSlice = 0;
      output_view_.Reset();
      HRESULT made = video_processor_->CreateVideoProcessorOutputView(
          output_texture_.Get(), &output_desc, &output_view_);
      if (!SUCCEEDED(made)) {
        return {D3D11Status::Codes::kCreateVideoProcessorOutputViewFailed,
                made};
      }
      D3D11_VIDEO_PROCESSOR_INPUT_VIEW_DESC input_desc = {0};
      input_desc.ViewDimension = D3D11_VPIV_DIMENSION_TEXTURE2D;
      input_desc.Texture2D.ArraySlice = array_slice_;
      input_desc.Texture2D.MipSlice = 0;
      input_view_.Reset();
      made = video_processor_->CreateVideoProcessorInputView(
          texture_.Get(), &input_desc, &input_view_);
      if (!SUCCEEDED(made)) {
        output_view_.Reset();
        return {D3D11Status::Codes::kCreateVideoProcessorInputViewFailed};
      }
#if !defined(NDEBUG)
      ++W10mCopies().views_made;
#endif
    }
    D3D11_VIDEO_PROCESSOR_STREAM stream = {0};
    stream.Enable = TRUE;
    stream.pInputSurface = input_view_.Get();
#if !defined(NDEBUG)
    const base::TimeTicks start = base::TimeTicks::Now();
#endif
    const HRESULT blt = video_processor_->VideoProcessorBlt(
        output_view_.Get(), 0, 1, &stream);
#if !defined(NDEBUG)
    const int64_t spent = (base::TimeTicks::Now() - start).InMicroseconds();
#endif
    if (SUCCEEDED(blt)) {
#if !defined(NDEBUG)
      W10mCopyCounts& c = W10mCopies();
      ++c.frames;
      c.blt_us += spent;
      c.worst_blt_us = std::max(c.worst_blt_us, spent);
      if (c.frames % 300 == 0 && W10mDiagnostics()) {
        LOG(WARNING) << "video: 300 frames copied as BGRA, the video "
                        "processor's Blt "
                     << c.blt_us / 300 << " us each on the CPU (worst "
                     << c.worst_blt_us / 1000 << " ms); views made "
                     << c.views_made << " times so far";
        c.blt_us = 0;
        c.worst_blt_us = 0;
      }
#endif
      return output_texture_wrapper_->ProcessTexture(shared_image_dest);
    }
    if (attempt == 1) {
      return {D3D11Status::Codes::kVideoProcessorBltFailed, blt};
    }
    output_view_.Reset();
    input_view_.Reset();
  }
  return D3D11Status::Codes::kVideoProcessorBltFailed;
#else

  D3D11_VIDEO_PROCESSOR_OUTPUT_VIEW_DESC output_view_desc = {
      D3D11_VPOV_DIMENSION_TEXTURE2D};
  output_view_desc.Texture2D.MipSlice = 0;
  ComD3D11VideoProcessorOutputView output_view;
  HRESULT hr = video_processor_->CreateVideoProcessorOutputView(
      output_texture_.Get(), &output_view_desc, &output_view);
  if (!SUCCEEDED(hr)) {
    return {D3D11Status::Codes::kCreateVideoProcessorOutputViewFailed, hr};
  }

  D3D11_VIDEO_PROCESSOR_INPUT_VIEW_DESC input_view_desc = {0};
  input_view_desc.ViewDimension = D3D11_VPIV_DIMENSION_TEXTURE2D;
  input_view_desc.Texture2D.ArraySlice = array_slice_;
  input_view_desc.Texture2D.MipSlice = 0;
  ComD3D11VideoProcessorInputView input_view;
  hr = video_processor_->CreateVideoProcessorInputView(
      texture_.Get(), &input_view_desc, &input_view);
  if (!SUCCEEDED(hr)) {
    return {D3D11Status::Codes::kCreateVideoProcessorInputViewFailed};
  }

  D3D11_VIDEO_PROCESSOR_STREAM streams = {0};
  streams.Enable = TRUE;
  streams.pInputSurface = input_view.Get();

  hr = video_processor_->VideoProcessorBlt(output_view.Get(),
                                           0,  // output_frameno
                                           1,  // stream_count
                                           &streams);
  if (!SUCCEEDED(hr)) {
    return {D3D11Status::Codes::kVideoProcessorBltFailed, hr};
  }

  return output_texture_wrapper_->ProcessTexture(shared_image_dest);
#endif  // defined(VENETIUM_W10M)
}

const gfx::Size& CopyingTexture2DWrapper::GetSize() const {
  return size_;
}

D3D11Status CopyingTexture2DWrapper::Init(
    scoped_refptr<base::SingleThreadTaskRunner> gpu_task_runner,
    GetCommandBufferHelperCB get_helper_cb,
    ComD3D11Texture2D texture,
    size_t array_slice,
    scoped_refptr<media::D3D11PictureBuffer> picture_buffer,
    PictureBufferGPUResourceInitDoneCB
        picture_buffer_gpu_resource_init_done_cb) {
  auto result = video_processor_->Init(size_.width(), size_.height());
  if (!result.is_ok())
    return std::move(result).AddHere();

  // Remember the texture + array_slice so later, ProcessTexture can still use
  // it.
  texture_ = texture;
  array_slice_ = array_slice;

  video_processor_->SetStreamColorSpace(input_color_space_);
  video_processor_->SetOutputColorSpace(output_color_space_);

  return output_texture_wrapper_->Init(
      std::move(gpu_task_runner), std::move(get_helper_cb), output_texture_,
      /*array_size=*/0, std::move(picture_buffer),
      std::move(picture_buffer_gpu_resource_init_done_cb));
}

}  // namespace media
