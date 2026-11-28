// Renders a Viewport3D scene: a gradient sky behind instanced, lit, and fogged meshes, then optionally finishes the image
// with glow, light shafts, tone mapping, color adjustments, and a vignette.
// The structs match SceneFrame, SceneLight, MeshInstance, SceneVertex, and PostProcessFrame in NativeUI.Graphics3D.

struct Frame {
    viewProjection: mat4x4<f32>,
    inverseViewProjection: mat4x4<f32>,
    skyTopColor: vec4<f32>,
    skyHorizonColor: vec4<f32>,
    groundHorizonColor: vec4<f32>,
    groundColor: vec4<f32>,
    skyParameters: vec4<f32>,
    cameraPosition: vec4<f32>,
    fogColor: vec4<f32>,
    fogParameters: vec4<f32>,
    hemisphereSkyColor: vec4<f32>,
    hemisphereGroundColor: vec4<f32>,
    causticsColor: vec4<f32>,
    causticsParameters: vec4<f32>,
    windDirection: vec4<f32>,
    windParameters: vec4<f32>,
    ambientLight: f32,
    lightCount: u32,
    fogAerialPerspective: f32,
    reserved: f32,
}

struct Light {
    direction: vec4<f32>,
    color: vec4<f32>,
}

struct Instance {
    world: mat4x4<f32>,
    normalTransform: mat4x4<f32>,
    color: vec4<f32>,
    emissiveColor: vec4<f32>,
    materialParameters: vec4<f32>,
}

struct VertexInput {
    @location(0) position: vec3<f32>,
    @location(1) normal: vec3<f32>,
    @location(2) color: vec4<f32>,
}

struct PostFrame {
    tonemap: vec4<f32>,
    adjustments: vec4<f32>,
    lightShaftColor: vec4<f32>,
    lightShaftParameters: vec4<f32>,
    vignetteColor: vec4<f32>,
    vignetteParameters: vec4<f32>,
}

struct TexelUniform {
    texel: vec2<f32>,
    reserved: vec2<f32>,
}

struct SkyOutput {
    @builtin(position) position: vec4<f32>,
    @location(0) ndc: vec2<f32>,
}

struct MeshOutput {
    @builtin(position) position: vec4<f32>,
    @location(0) worldPosition: vec3<f32>,
    @location(1) normal: vec3<f32>,
    @location(2) color: vec4<f32>,
    @location(3) emissiveColor: vec3<f32>,
    @location(4) detailPosition: vec3<f32>,
    @location(5) detailAmount: f32,
}

struct PostOutput {
    @builtin(position) position: vec4<f32>,
    @location(0) uv: vec2<f32>,
}

@group(0) @binding(0) var<uniform> frame: Frame;
@group(0) @binding(1) var<storage, read> lights: array<Light>;
@group(1) @binding(0) var<storage, read> instances: array<Instance>;

@group(0) @binding(0) var s_linearClamp: sampler;
@group(0) @binding(1) var<uniform> post: PostFrame;
@group(0) @binding(2) var<uniform> texelUniform: TexelUniform;
@group(0) @binding(3) var sceneTex: texture_2d<f32>;
@group(0) @binding(4) var glowTex: texture_2d<f32>;
@group(0) @binding(5) var shaftsTex: texture_2d<f32>;

const PI_2: f32 = 1.57079632679;
const PI: f32 = 3.14159265359;
const LUMINANCE: vec3<f32> = vec3<f32>(0.2126, 0.7152, 0.0722);

fn fullScreenCorner(vertexId: u32) -> vec2<f32> {
    let x = f32((vertexId << 1u) & 2u);
    let y = f32(vertexId & 2u);
    return vec2<f32>(x, y) * 2.0 - 1.0;
}

fn srgbToLinear(color: vec3<f32>) -> vec3<f32> {
    let low = color / 12.92;
    let high = pow((color + 0.055) / 1.055, vec3<f32>(2.4));
    return select(high, low, color <= vec3<f32>(0.04045));
}

fn linearToSrgb(color: vec3<f32>) -> vec3<f32> {
    let clamped = clamp(color, vec3<f32>(0.0), vec3<f32>(1.0));
    let low = clamped * 12.92;
    let high = 1.055 * pow(clamped, vec3<f32>(1.0 / 2.4)) - 0.055;
    return select(high, low, clamped <= vec3<f32>(0.0031308));
}

fn blendSky(fromColor: vec3<f32>, toColor: vec3<f32>, elevation: f32, curve: f32, energy: f32) -> vec3<f32> {
    let amount = clamp(1.0 - pow(1.0 - elevation, 1.0 / max(curve, 0.001)), 0.0, 1.0);
    return min(vec3<f32>(1.0), mix(fromColor, toColor, amount) * energy);
}

fn skyColor(direction: vec3<f32>) -> vec3<f32> {
    let angleFromTop = acos(clamp(direction.y, -1.0, 1.0));
    if (angleFromTop <= PI_2) {
        return blendSky(
            frame.skyHorizonColor.rgb,
            frame.skyTopColor.rgb,
            1.0 - angleFromTop / PI_2,
            frame.skyParameters.x,
            frame.skyParameters.z
        );
    }
    return blendSky(
        frame.groundHorizonColor.rgb,
        frame.groundColor.rgb,
        angleFromTop / PI_2 - 1.0,
        frame.skyParameters.y,
        frame.skyParameters.z
    );
}

fn skyColorAt(ndc: vec2<f32>) -> vec3<f32> {
    let near = frame.inverseViewProjection * vec4<f32>(ndc, 0.0, 1.0);
    let far = frame.inverseViewProjection * vec4<f32>(ndc, 1.0, 1.0);
    return skyColor(normalize(far.xyz / far.w - near.xyz / near.w));
}

@vertex
fn skyVertex(@builtin(vertex_index) vertexId: u32) -> SkyOutput {
    let corner = fullScreenCorner(vertexId);
    var output: SkyOutput;
    output.position = vec4<f32>(corner, 0.0, 1.0);
    output.ndc = corner;
    return output;
}

@fragment
fn skyFragment(input: SkyOutput) -> @location(0) vec4<f32> {
    if (frame.skyParameters.w == 0.0) {
        discard;
    }
    return vec4<f32>(skyColorAt(input.ndc), 1.0);
}

@fragment
fn skyFragmentHdr(input: SkyOutput) -> @location(0) vec4<f32> {
    if (frame.skyParameters.w == 0.0) {
        discard;
    }
    return vec4<f32>(srgbToLinear(skyColorAt(input.ndc)), 1.0);
}

fn latticeHash(cell: vec3<f32>) -> f32 {
    let lattice = vec3<i32>(cell);
    var hash = (u32(lattice.x) * 73856093u) ^ (u32(lattice.y) * 19349663u) ^ (u32(lattice.z) * 83492791u);
    hash = hash ^ (hash >> 13u);
    hash = hash * 0x5bd1e995u;
    hash = hash ^ (hash >> 15u);
    return f32(hash & 0xFFFFFFu) / 16777216.0;
}

fn valueNoise(position: vec3<f32>) -> f32 {
    let cell = floor(position);
    let local = position - cell;
    let blend = local * local * (3.0 - 2.0 * local);
    let x00 = mix(latticeHash(cell), latticeHash(cell + vec3<f32>(1.0, 0.0, 0.0)), blend.x);
    let x10 = mix(latticeHash(cell + vec3<f32>(0.0, 1.0, 0.0)), latticeHash(cell + vec3<f32>(1.0, 1.0, 0.0)), blend.x);
    let x01 = mix(latticeHash(cell + vec3<f32>(0.0, 0.0, 1.0)), latticeHash(cell + vec3<f32>(1.0, 0.0, 1.0)), blend.x);
    let x11 = mix(latticeHash(cell + vec3<f32>(0.0, 1.0, 1.0)), latticeHash(cell + vec3<f32>(1.0, 1.0, 1.0)), blend.x);
    return mix(mix(x00, x10, blend.y), mix(x01, x11, blend.y), blend.z);
}

fn fractalNoise(positionIn: vec3<f32>) -> f32 {
    var position = positionIn;
    var sum = 0.0;
    var weight = 0.5;
    var total = 0.0;
    for (var octave = 0; octave < 3; octave = octave + 1) {
        sum = sum + valueNoise(position) * weight;
        total = total + weight;
        position = position * 2.03 + vec3<f32>(17.1, 9.2, 3.7);
        weight = weight * 0.5;
    }
    return sum / total;
}

fn windOffset(instance: Instance, localPosition: vec3<f32>) -> vec3<f32> {
    let response = instance.materialParameters.z;
    if (frame.windParameters.w == 0.0 || response == 0.0) {
        return vec3<f32>(0.0);
    }

    let origin = instance.world[3].xyz;
    let height = length(instance.world[1].xyz);
    let phase = dot(origin.xz, vec2<f32>(0.37, 0.21));
    let time = frame.windParameters.z * frame.windParameters.y * 2.0 * PI;
    let sway = sin(time + phase) + frame.windParameters.x * sin(time * 2.3 + phase * 1.7);
    let bend = frame.windDirection.w * response * localPosition.y * localPosition.y * sway;
    return frame.windDirection.xyz * bend * height;
}

@vertex
fn meshVertex(
    source: VertexInput,
    @builtin(instance_index) instanceId: u32
) -> MeshOutput {
    let instance = instances[instanceId];
    let localPosition = source.position;
    var worldPosition = instance.world * vec4<f32>(localPosition, 1.0);
    worldPosition = vec4<f32>(worldPosition.xyz + windOffset(instance, localPosition), worldPosition.w);

    var output: MeshOutput;
    output.position = frame.viewProjection * worldPosition;
    output.worldPosition = worldPosition.xyz;
    output.normal = (instance.normalTransform * vec4<f32>(source.normal, 0.0)).xyz;
    output.color = instance.color * source.color;
    output.emissiveColor = instance.emissiveColor.rgb;
    output.detailPosition = localPosition / instance.materialParameters.x + instance.world[3].xyz * 0.37;
    output.detailAmount = instance.materialParameters.y;
    return output;
}

fn causticsLayer(position: vec2<f32>, seconds: f32) -> f32 {
    let bent = position + 0.6 * vec2<f32>(sin(position.y * 1.3 + seconds), cos(position.x * 1.1 - seconds * 0.8));
    let waves = sin(bent.x * 2.1 + seconds * 0.7) + sin(bent.y * 2.3 - seconds * 0.9) + sin((bent.x + bent.y) * 1.7 + seconds * 0.5);
    return pow(clamp(1.0 - abs(waves) / 1.5, 0.0, 1.0), 6.0);
}

fn causticsPattern(position: vec2<f32>, seconds: f32) -> f32 {
    return causticsLayer(position, seconds) + 0.6 * causticsLayer(position * 1.7 + vec2<f32>(3.1, 1.3), seconds * 1.3);
}

fn fogAmount(distance: f32) -> f32 {
    if (frame.fogParameters.w == 1.0) {
        let near = frame.fogParameters.x;
        let far = frame.fogParameters.y;
        if (far <= near) {
            return step(far, distance);
        }
        return clamp((distance - near) / (far - near), 0.0, 1.0);
    }

    let thickness = frame.fogParameters.z * distance;
    if (frame.fogParameters.w == 2.0) {
        return 1.0 - exp(-thickness * thickness);
    }
    return 0.0;
}

fn shadeMesh(input: MeshOutput, isClamped: bool) -> vec3<f32> {
    var normal = normalize(input.normal);
    var surface = input.color.rgb;
    if (input.detailAmount > 0.0) {
        let noise = fractalNoise(input.detailPosition);
        let stepSize = 0.08;
        let gradient = vec3<f32>(
            fractalNoise(input.detailPosition + vec3<f32>(stepSize, 0.0, 0.0)) - noise,
            fractalNoise(input.detailPosition + vec3<f32>(0.0, stepSize, 0.0)) - noise,
            fractalNoise(input.detailPosition + vec3<f32>(0.0, 0.0, stepSize)) - noise
        ) / stepSize;
        normal = normalize(normal - gradient * input.detailAmount * 0.35);
        surface = surface * (1.0 + input.detailAmount * (noise - 0.5) * 1.2);
    }

    var received = vec3<f32>(frame.ambientLight)
        + mix(frame.hemisphereGroundColor.rgb, frame.hemisphereSkyColor.rgb, normal.y * 0.5 + 0.5);
    for (var i = 0u; i < frame.lightCount; i = i + 1u) {
        let facing = dot(normal, lights[i].direction.xyz);
        if (facing > 0.0) {
            received = received + lights[i].color.rgb * facing;
        }
    }

    if (frame.causticsColor.w != 0.0 && normal.y > 0.0) {
        let pos = input.worldPosition.xz / frame.causticsParameters.x;
        received = received + frame.causticsColor.rgb * causticsPattern(pos, frame.causticsParameters.y) * normal.y;
    }

    var color = surface * received + input.emissiveColor;
    if (isClamped) {
        color = min(vec3<f32>(1.0), color);
    }

    let toSurface = input.worldPosition - frame.cameraPosition.xyz;
    let distance = length(toSurface);
    var fogColor = frame.fogColor.rgb;
    if (frame.fogAerialPerspective > 0.0 && frame.skyParameters.w != 0.0) {
        fogColor = mix(fogColor, srgbToLinear(skyColor(toSurface / max(distance, 0.0001))), frame.fogAerialPerspective);
    }

    return mix(color, fogColor, fogAmount(distance));
}

@fragment
fn meshFragment(input: MeshOutput) -> @location(0) vec4<f32> {
    let color = shadeMesh(input, true);
    return vec4<f32>(linearToSrgb(color) * input.color.a, input.color.a);
}

@fragment
fn meshFragmentHdr(input: MeshOutput) -> @location(0) vec4<f32> {
    let color = shadeMesh(input, false);
    return vec4<f32>(color * input.color.a, input.color.a);
}

@vertex
fn postVertex(@builtin(vertex_index) vertexId: u32) -> PostOutput {
    let corner = fullScreenCorner(vertexId);
    var output: PostOutput;
    output.position = vec4<f32>(corner, 0.0, 1.0);
    output.uv = vec2<f32>(corner.x * 0.5 + 0.5, 0.5 - corner.y * 0.5);
    return output;
}

fn downsample(source: texture_2d<f32>, uv: vec2<f32>, texel: vec2<f32>) -> vec3<f32> {
    let a = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(-2.0, -2.0)).rgb;
    let b = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(0.0, -2.0)).rgb;
    let c = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(2.0, -2.0)).rgb;
    let d = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(-2.0, 0.0)).rgb;
    let e = textureSample(source, s_linearClamp, uv).rgb;
    let f = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(2.0, 0.0)).rgb;
    let g = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(-2.0, 2.0)).rgb;
    let h = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(0.0, 2.0)).rgb;
    let i = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(2.0, 2.0)).rgb;
    let j = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(-1.0, -1.0)).rgb;
    let k = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(1.0, -1.0)).rgb;
    let l = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(-1.0, 1.0)).rgb;
    let m = textureSample(source, s_linearClamp, uv + texel * vec2<f32>(1.0, 1.0)).rgb;
    return e * 0.125 + (a + c + g + i) * 0.03125 + (b + d + f + h) * 0.0625 + (j + k + l + m) * 0.125;
}

@fragment
fn glowThreshold(input: PostOutput) -> @location(0) vec4<f32> {
    let color = downsample(sceneTex, input.uv, texelUniform.texel);
    let brightness = max(color.r, max(color.g, color.b));
    let threshold = post.adjustments.z;
    let knee = threshold * 0.5 + 0.0001;
    let soft = clamp(brightness - threshold + knee, 0.0, 2.0 * knee);
    let softFactor = soft * soft / (4.0 * knee);
    let contribution = max(softFactor, brightness - threshold) / max(brightness, 0.0001);
    return vec4<f32>(color * contribution, 1.0);
}

@fragment
fn glowDownsample(input: PostOutput) -> @location(0) vec4<f32> {
    return vec4<f32>(downsample(sceneTex, input.uv, texelUniform.texel), 1.0);
}

@fragment
fn glowUpsample(input: PostOutput) -> @location(0) vec4<f32> {
    let texel = texelUniform.texel;
    var sum = textureSample(sceneTex, s_linearClamp, input.uv).rgb * 4.0;
    sum = sum + (
        textureSample(sceneTex, s_linearClamp, input.uv + texel * vec2<f32>(-1.0, 0.0)).rgb
        + textureSample(sceneTex, s_linearClamp, input.uv + texel * vec2<f32>(1.0, 0.0)).rgb
        + textureSample(sceneTex, s_linearClamp, input.uv + texel * vec2<f32>(0.0, -1.0)).rgb
        + textureSample(sceneTex, s_linearClamp, input.uv + texel * vec2<f32>(0.0, 1.0)).rgb
    ) * 2.0;
    sum = sum + textureSample(sceneTex, s_linearClamp, input.uv + texel * vec2<f32>(-1.0, -1.0)).rgb
        + textureSample(sceneTex, s_linearClamp, input.uv + texel * vec2<f32>(1.0, -1.0)).rgb
        + textureSample(sceneTex, s_linearClamp, input.uv + texel * vec2<f32>(-1.0, 1.0)).rgb
        + textureSample(sceneTex, s_linearClamp, input.uv + texel * vec2<f32>(1.0, 1.0)).rgb;
    return vec4<f32>(sum / 16.0 * post.adjustments.w, 1.0);
}

@fragment
fn lightShafts(input: PostOutput) -> @location(0) vec4<f32> {
    let samples = 48;
    let toLight = post.lightShaftParameters.xy - input.uv;
    let stepSize = toLight / f32(samples) * 0.9;
    var uv = input.uv;
    var weight = 1.0;
    var sum = vec3<f32>(0.0);
    for (var i = 0; i < samples; i = i + 1) {
        uv = uv + stepSize;
        let color = textureSample(sceneTex, s_linearClamp, uv).rgb;
        let bright = clamp((dot(color, LUMINANCE) - 0.25) * 2.0, 0.0, 1.0);
        sum = sum + color * bright * weight;
        weight = weight * post.lightShaftParameters.z;
    }
    return vec4<f32>(sum / f32(samples) * post.lightShaftColor.rgb * post.lightShaftColor.w, 1.0);
}

fn toneMapAces(colorIn: vec3<f32>) -> vec3<f32> {
    let color = max(colorIn, vec3<f32>(0.0));
    return clamp(color * (2.51 * color + 0.03) / (color * (2.43 * color + 0.59) + 0.14), vec3<f32>(0.0), vec3<f32>(1.0));
}

@fragment
fn composite(input: PostOutput) -> @location(0) vec4<f32> {
    let sceneColor = textureSample(sceneTex, s_linearClamp, input.uv);
    var color = sceneColor.rgb;
    if (post.adjustments.w > 0.0) {
        color = color + textureSample(glowTex, s_linearClamp, input.uv).rgb * post.adjustments.y;
    }
    if (post.lightShaftColor.w > 0.0) {
        color = color + textureSample(shaftsTex, s_linearClamp, input.uv).rgb;
    }

    color = color * post.tonemap.x;
    if (post.tonemap.y == 1.0) {
        color = toneMapAces(color);
    } else {
        color = clamp(color, vec3<f32>(0.0), vec3<f32>(1.0));
    }

    var encoded = linearToSrgb(color) * post.tonemap.z;
    encoded = (encoded - 0.5) * post.tonemap.w + 0.5;
    encoded = mix(vec3<f32>(dot(encoded, LUMINANCE)), encoded, post.adjustments.x);

    let centered = (input.uv - 0.5) * vec2<f32>(post.vignetteParameters.y, 1.0);
    let smoothness = post.vignetteParameters.x;
    let vignette = smoothstep(0.75 - smoothness * 0.5, 0.75 + smoothness * 0.25, length(centered) * 1.2);
    encoded = mix(encoded, linearToSrgb(post.vignetteColor.rgb), vignette * post.vignetteColor.w);

    return vec4<f32>(clamp(encoded, vec3<f32>(0.0), vec3<f32>(1.0)) * sceneColor.a, sceneColor.a);
}
