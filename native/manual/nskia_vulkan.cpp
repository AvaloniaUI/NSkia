// The default Vulkan memory allocator (VMA). Ganesh and Graphite need VulkanBackendContext::fMemoryAllocator, and
// its factory is compiled into the archives but declared only in a private header, so it is declared here.
#include "nskia_common.h"
#include "include/gpu/GpuTypes.h"
#include "include/gpu/vk/VulkanBackendContext.h"
#include "include/gpu/vk/VulkanMemoryAllocator.h"

#if defined(SK_VULKAN)

namespace skgpu {
enum class ThreadSafe : bool { kNo = false, kYes = true };  // src/gpu/GpuTypesPriv.h
namespace VulkanMemoryAllocators {
sk_sp<VulkanMemoryAllocator> Make(const VulkanBackendContext&, ThreadSafe);
}
}  // namespace skgpu

extern "C" {

NSKIA_API skgpu::VulkanMemoryAllocator* nskia_manual_VulkanMemoryAllocators_Make(const skgpu::VulkanBackendContext* context,
                                                                                 uint8_t threadSafe) noexcept {
    return skgpu::VulkanMemoryAllocators::Make(*context, threadSafe ? skgpu::ThreadSafe::kYes : skgpu::ThreadSafe::kNo).release();
}

}  // extern "C"

#endif  // defined(SK_VULKAN)
