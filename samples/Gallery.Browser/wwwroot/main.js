import { dotnet } from './_framework/dotnet.js';

const canvas = document.getElementById('gallery');
const context = canvas.getContext('2d');

const { setModuleImports, getAssemblyExports, getConfig, runMain } = await dotnet.create();
setModuleImports('main.js', {
    present: (pixels, width, height) => {
        // pixels is a view of .NET memory: copy it before the next frame reuses the buffer.
        context.putImageData(new ImageData(new Uint8ClampedArray(pixels.slice()), width, height), 0, 0);
    },
});
const exports = (await getAssemblyExports(getConfig().mainAssemblyName)).GalleryInterop;
await runMain();

canvas.addEventListener('click', e => exports.Click(e.offsetX > canvas.clientWidth / 2));
const start = performance.now();
function frame(now) {
    const width = Math.floor(canvas.clientWidth * devicePixelRatio);
    const height = Math.floor(canvas.clientHeight * devicePixelRatio);
    if (canvas.width !== width || canvas.height !== height) {
        canvas.width = width;
        canvas.height = height;
    }
    exports.Frame(width, height, (now - start) / 1000);
    requestAnimationFrame(frame);
}
requestAnimationFrame(frame);
