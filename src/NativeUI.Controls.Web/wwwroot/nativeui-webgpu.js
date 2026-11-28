let unavailableLogged = false;

function logUnavailable(reason) {
  if (!unavailableLogged) {
    unavailableLogged = true;
    console.warn("WebGPU unavailable:", reason);
  }
}

export const WebGpuInterop = {
  async requestDevice() {
    if (!navigator.gpu) {
      logUnavailable("navigator.gpu is not supported in this browser.");
      return null;
    }
    const adapter = await navigator.gpu.requestAdapter();
    if (!adapter) {
      logUnavailable("No WebGPU adapter was found.");
      return null;
    }
    return await adapter.requestDevice();
  },

  onDeviceLost(device, callback) {
    device.lost.then((info) => {
      callback(info?.message ?? "WebGPU device lost.");
    });
  },

  getPreferredCanvasFormat() {
    return navigator.gpu.getPreferredCanvasFormat();
  },

  getDevicePixelRatio() {
    return window.devicePixelRatio || 1;
  },

  configureCanvas(canvas, device, format, pixelWidth, pixelHeight) {
    canvas.width = pixelWidth;
    canvas.height = pixelHeight;
    const context = canvas.getContext("webgpu");
    if (!context) return null;
    context.configure({
      device,
      format,
      alphaMode: "premultiplied"
    });
    return context;
  },

  getCurrentTextureView(context) {
    return context.getCurrentTexture().createView();
  },

  createShaderModule(device, code) {
    return device.createShaderModule({ code });
  },

  createSampler(device) {
    return device.createSampler({
      magFilter: "linear",
      minFilter: "linear",
      addressModeU: "clamp-to-edge",
      addressModeV: "clamp-to-edge"
    });
  },

  createBuffer(device, size, usage) {
    return device.createBuffer({ size, usage });
  },

  writeBuffer(device, buffer, offset, data) {
    device.queue.writeBuffer(buffer, offset, data.slice());
  },

  destroyBuffer(buffer) {
    buffer.destroy();
  },

  createTexture(device, width, height, format, usage, sampleCount) {
    return device.createTexture({
      size: [width, height, 1],
      format,
      usage,
      sampleCount
    });
  },

  createTextureView(texture) {
    return texture.createView();
  },

  destroyTexture(texture) {
    texture.destroy();
  },

  createRenderPipeline(
    device,
    module,
    vertexEntry,
    fragmentEntry,
    colorFormat,
    depthFormat,
    sampleCount,
    blendMode,
    hasVertexBuffer,
    cullBack
  ) {
    const blend = blendMode === 1
      ? {
          color: { srcFactor: "one", dstFactor: "one-minus-src-alpha", operation: "add" },
          alpha: { srcFactor: "one", dstFactor: "one-minus-src-alpha", operation: "add" }
        }
      : blendMode === 2
        ? {
            color: { srcFactor: "one", dstFactor: "one", operation: "add" },
            alpha: { srcFactor: "one", dstFactor: "one", operation: "add" }
          }
        : undefined;

    const buffers = hasVertexBuffer
      ? [{
          arrayStride: 40,
          attributes: [
            { shaderLocation: 0, offset: 0, format: "float32x3" },
            { shaderLocation: 1, offset: 12, format: "float32x3" },
            { shaderLocation: 2, offset: 24, format: "float32x4" }
          ]
        }]
      : [];

    const descriptor = {
      layout: "auto",
      vertex: {
        module,
        entryPoint: vertexEntry,
        buffers
      },
      fragment: {
        module,
        entryPoint: fragmentEntry,
        targets: [{ format: colorFormat, blend }]
      },
      primitive: {
        topology: "triangle-list",
        cullMode: cullBack ? "back" : "none",
        frontFace: "ccw"
      },
      multisample: sampleCount > 1 ? { count: sampleCount } : undefined
    };

    if (depthFormat) {
      descriptor.depthStencil = {
        format: depthFormat,
        depthWriteEnabled: cullBack,
        depthCompare: cullBack ? "less" : "always"
      };
    }

    return device.createRenderPipeline(descriptor);
  },

  createSkyBindGroup(device, pipeline, frameBuffer) {
    return device.createBindGroup({
      layout: pipeline.getBindGroupLayout(0),
      entries: [{ binding: 0, resource: { buffer: frameBuffer } }]
    });
  },

  createMeshBindGroup(device, pipeline, frameBuffer, lightBuffer) {
    return device.createBindGroup({
      layout: pipeline.getBindGroupLayout(0),
      entries: [
        { binding: 0, resource: { buffer: frameBuffer } },
        { binding: 1, resource: { buffer: lightBuffer } }
      ]
    });
  },

  createInstanceBindGroup(device, pipeline, instanceBuffer) {
    return device.createBindGroup({
      layout: pipeline.getBindGroupLayout(1),
      entries: [{ binding: 0, resource: { buffer: instanceBuffer } }]
    });
  },

  createPostBindGroup(device, pipeline, sampler, postBuffer, texelBuffer, sceneView, glowView, shaftsView) {
    const entries = [{ binding: 0, resource: sampler }];
    if (postBuffer) entries.push({ binding: 1, resource: { buffer: postBuffer } });
    if (texelBuffer) entries.push({ binding: 2, resource: { buffer: texelBuffer } });
    if (sceneView) entries.push({ binding: 3, resource: sceneView });
    if (glowView) entries.push({ binding: 4, resource: glowView });
    if (shaftsView) entries.push({ binding: 5, resource: shaftsView });
    return device.createBindGroup({
      layout: pipeline.getBindGroupLayout(0),
      entries
    });
  },

  createCommandEncoder(device) {
    return device.createCommandEncoder();
  },

  beginRenderPass(encoder, colorView, resolveView, depthView, loadClear) {
    const colorAttachment = {
      view: colorView,
      resolveTarget: resolveView || undefined,
      loadOp: loadClear ? "clear" : "load",
      storeOp: resolveView ? "discard" : "store",
      clearValue: { r: 0, g: 0, b: 0, a: 0 }
    };

    const descriptor = { colorAttachments: [colorAttachment] };
    if (depthView) {
      descriptor.depthStencilAttachment = {
        view: depthView,
        depthLoadOp: "clear",
        depthStoreOp: "discard",
        depthClearValue: 1.0
      };
    }

    return encoder.beginRenderPass(descriptor);
  },

  setPipeline(pass, pipeline) {
    pass.setPipeline(pipeline);
  },

  setBindGroup(pass, index, bindGroup) {
    pass.setBindGroup(index, bindGroup);
  },

  setVertexBuffer(pass, slot, buffer) {
    pass.setVertexBuffer(slot, buffer);
  },

  setIndexBuffer(pass, buffer) {
    pass.setIndexBuffer(buffer, "uint32");
  },

  draw(pass, vertexCount) {
    pass.draw(vertexCount);
  },

  drawIndexed(pass, indexCount, instanceCount, firstIndex, firstInstance) {
    pass.drawIndexed(indexCount, instanceCount, firstIndex, 0, firstInstance);
  },

  endPass(pass) {
    pass.end();
  },

  submit(device, encoder) {
    device.queue.submit([encoder.finish()]);
  }
};
