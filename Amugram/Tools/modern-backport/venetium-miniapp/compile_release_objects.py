"""Recompile the Mini Apps release objects after a toolchain-only GN regeneration.

Use only with an existing complete build tree. This does not rebuild Chromium
prerequisites or update Ninja's dependency log. Link with optimize_arm_layout.py
only after confirming the remaining dependency objects match the pinned build.
"""
import argparse
import concurrent.futures
import json
from pathlib import Path
import subprocess

UPSTREAM = {
    'obj/media/renderers/renderers/video_renderer_impl.obj',
    'obj/media/gpu/gpu/d3d11_video_decoder_wrapper.obj',
    'obj/media/gpu/gpu/d3d11_copying_texture_wrapper.obj',
    'obj/gpu/command_buffer/service/gles2_sources/gr_shader_cache.obj',
    'obj/components/viz/service/service/external_begin_frame_source_w10m.obj',
    'obj/components/subresource_filter/core/common/common/document_subresource_filter.obj',
}
PREFIX = 'obj/venetium_w10m/venetium_miniapp_engine/'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('build', 'ninja', 'clang'):
        parser.add_argument('--' + name, type=Path, required=True)
    parser.add_argument('--jobs', type=int, default=4)
    args = parser.parse_args()
    build = args.build.resolve()
    clang = args.clang.resolve()
    if args.jobs < 1 or not clang.is_file() or not (build / 'build.ninja').is_file():
        parser.error('Invalid build directory, compiler or job count')
    rows = json.loads(subprocess.check_output(
        [str(args.ninja.resolve()), '-t', 'compdb', 'cxx'], cwd=build))
    selected = {}
    for row in rows:
        output = row['output'].replace('\\', '/')
        if output.startswith(PREFIX) or output in UPSTREAM:
            if output in selected:
                raise RuntimeError('Duplicate output: ' + output)
            selected[output] = row
    if not UPSTREAM.issubset(selected) or len(selected) != 32 + len(UPSTREAM):
        raise RuntimeError('Unexpected target graph; inspect before compiling')

    def compile_row(row):
        result = subprocess.run(row['command'], executable=str(clang), cwd=build,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if result.returncode:
            raise RuntimeError(row['output'] + '\n' + result.stdout.decode(errors='replace')[-6000:])

    with concurrent.futures.ThreadPoolExecutor(max_workers=args.jobs) as pool:
        list(pool.map(compile_row, selected.values()))
    print(f'Compiled {len(selected)} release objects')


if __name__ == '__main__':
    main()
