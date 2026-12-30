/*
 * The Vulkan objects under wgpu's (Linux and Android). Not part of wgpu-native: Fuju's patch adds these functions
 * (third_party/wgpu-native/src/fuju_vulkan.rs, patches/wgpu-native.patch) so that the renderer can import a buffer of
 * the system's and draw or copy it into a wgpu texture with commands of its own: an Android hardware buffer
 * (WgpuRenderer.HardwareBuffer.cs) or a Linux DMA-BUF (WgpuRenderer.DmaBuf.cs).
 *
 * wgpuAdapterRequestDevice also enables, where the device has them all: on Android (Vulkan 1.1)
 * VK_ANDROID_external_memory_android_hardware_buffer, VK_EXT_queue_family_foreign and VK_KHR_external_semaphore_fd; on
 * Linux (Vulkan 1.2) VK_KHR_external_memory_fd, VK_EXT_external_memory_dma_buf, VK_EXT_image_drm_format_modifier,
 * VK_EXT_queue_family_foreign and VK_KHR_external_semaphore_fd. With the wgpu-hal patch, every device that supports
 * samplerYcbcrConversion has it enabled.
 */
#ifndef FUJU_VULKAN_H
#define FUJU_VULKAN_H

#include <stdbool.h>
#include <stdint.h>
#include "webgpu.h"

#ifdef __cplusplus
extern "C" {
#endif

typedef struct FujuVulkanDevice {
    void* getInstanceProcAddr; /* PFN_vkGetInstanceProcAddr of wgpu's loader */
    void* instance;            /* VkInstance */
    void* physicalDevice;      /* VkPhysicalDevice */
    void* device;              /* VkDevice */
    void* queue;               /* VkQueue */
    uint32_t queueFamilyIndex;
    uint32_t systemBuffers; /* 1 when the device was made with the extensions above, else 0 */
} FujuVulkanDevice;

/* Fills *result with the device's Vulkan objects; false (and *result untouched) when the device is not a Vulkan one. */
bool fujuDeviceGetVulkan(WGPUDevice device, FujuVulkanDevice* result);

/* The texture's VkImage, or 0 when it is not a Vulkan texture or has been destroyed. */
uint64_t fujuTextureGetVulkanImage(WGPUTexture texture);

/*
 * Calls record with the encoder's VkCommandBuffer, recording, for commands of the caller's own. The encoder must not
 * have been used, and is then only finished: wgpu tracks nothing those commands do, so they leave every resource
 * wgpu knows in the state wgpu expects. False when the encoder is not a new Vulkan one, without calling record.
 */
bool fujuCommandEncoderRecordVulkan(WGPUCommandEncoder encoder, void (*record)(void* userdata, void* commandBuffer),
                                    void* userdata);

/* Has the queue's next submission signal a binary VkSemaphore as well. False when the queue is not a Vulkan one. */
bool fujuQueueAddVulkanSignalSemaphore(WGPUQueue queue, uint64_t semaphore);

#ifdef __cplusplus
}
#endif

#endif
