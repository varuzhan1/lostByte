#import <ARKit/ARKit.h>
#import <Vision/Vision.h>
#import <CoreVideo/CoreVideo.h>
#import <os/lock.h>
// The legs of the player in the picture of ARKit, for the kick with the real foot. Apple Vision and the depth of LiDAR run on this phone only.
// A picture lives until its small mask is ready: nothing is written, kept or sent. The rules are in Core/Kick.cs.
static const int W = 128, H = 96;
struct Session { int version; void* sessionPtr; };      // UnityXRNativeSession_1
struct Mark { double head[17]; uint8_t mask[W * H]; float depth[W * H]; bool deep; };
static os_unfair_lock guard = OS_UNFAIR_LOCK_INIT;
static Mark ready, work;
static bool fresh, busy;
static VNGeneratePersonSegmentationRequest* request;
static dispatch_queue_t line;

static bool Shrink(CVPixelBufferRef from) {
    if (!from || CVPixelBufferGetPixelFormatType(from) != kCVPixelFormatType_OneComponent8) return false;
    if (CVPixelBufferLockBaseAddress(from, kCVPixelBufferLock_ReadOnly) != kCVReturnSuccess) return false;
    const uint8_t* p = (const uint8_t*)CVPixelBufferGetBaseAddress(from);
    size_t w = CVPixelBufferGetWidth(from), h = CVPixelBufferGetHeight(from), row = CVPixelBufferGetBytesPerRow(from);
    bool ok = p && w >= W && h >= H;
    if (ok) for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
        size_t x0 = x * w / W, x1 = (x + 1) * w / W, y0 = y * h / H, y1 = (y + 1) * h / H; unsigned sum = 0, n = 0;
        for (size_t v = y0; v < y1; v++) for (size_t u = x0; u < x1; u++) { sum += p[v * row + u]; n++; }
        work.mask[y * W + x] = (uint8_t)(n ? sum / n : 0);
    }
    CVPixelBufferUnlockBaseAddress(from, kCVPixelBufferLock_ReadOnly);
    return ok;
}
static bool Measure(CVPixelBufferRef from) {
    if (!from || CVPixelBufferGetPixelFormatType(from) != kCVPixelFormatType_DepthFloat32) return false;
    if (CVPixelBufferLockBaseAddress(from, kCVPixelBufferLock_ReadOnly) != kCVReturnSuccess) return false;
    const uint8_t* p = (const uint8_t*)CVPixelBufferGetBaseAddress(from);
    size_t w = CVPixelBufferGetWidth(from), h = CVPixelBufferGetHeight(from), row = CVPixelBufferGetBytesPerRow(from);
    if (p) for (int y = 0; y < H; y++) {
        const float* q = (const float*)(p + (size_t)((y + .5) * h / H) * row);
        for (int x = 0; x < W; x++) { float d = q[(size_t)((x + .5) * w / W)]; work.depth[y * W + x] = isfinite(d) ? d : 0; }
    }
    CVPixelBufferUnlockBaseAddress(from, kCVPixelBufferLock_ReadOnly);
    return p != NULL;
}
// Takes the newest picture when the last one is finished. Returns 0 when there is nothing to do.
extern "C" int LKFootAsk(void* native, int quick) {
    if (!native) return 0;
    os_unfair_lock_lock(&guard); bool wait = busy; os_unfair_lock_unlock(&guard);
    if (wait) return 0;
    void* pointer = ((Session*)native)->sessionPtr; if (!pointer) return 0;
    ARSession* session = (__bridge ARSession*)pointer;
    ARFrame* frame = session.currentFrame;
    if (!frame || !frame.capturedImage || frame.camera.trackingState != ARTrackingStateNormal) return 0;
    double head[17]; simd_float4x4 at = frame.camera.transform; simd_float3x3 lens = frame.camera.intrinsics; CGSize size = frame.camera.imageResolution;
    for (int c = 0; c < 4; c++) for (int r = 0; r < 3; r++) head[c * 3 + r] = at.columns[c][r];
    head[12] = lens.columns[0][0] * W / size.width; head[13] = lens.columns[1][1] * H / size.height;
    head[14] = lens.columns[2][0] * W / size.width; head[15] = lens.columns[2][1] * H / size.height; head[16] = frame.timestamp;
    NSData* told = [NSData dataWithBytes:head length:sizeof head];
    CVPixelBufferRef image = CVPixelBufferRetain(frame.capturedImage);
    ARDepthData* data = frame.sceneDepth ?: frame.smoothedSceneDepth;
    CVPixelBufferRef depth = data ? CVPixelBufferRetain(data.depthMap) : NULL;
    if (!line) line = dispatch_queue_create("shotzone.foot", dispatch_queue_attr_make_with_qos_class(DISPATCH_QUEUE_SERIAL, QOS_CLASS_USER_INITIATED, 0));
    os_unfair_lock_lock(&guard); busy = true; os_unfair_lock_unlock(&guard);
    dispatch_async(line, ^{
        bool ok = false;
        @autoreleasepool {
            if (!request) { request = [[VNGeneratePersonSegmentationRequest alloc] init]; request.outputPixelFormat = kCVPixelFormatType_OneComponent8; }
            request.qualityLevel = quick ? VNGeneratePersonSegmentationRequestQualityLevelFast : VNGeneratePersonSegmentationRequestQualityLevelBalanced;
            VNImageRequestHandler* handler = [[VNImageRequestHandler alloc] initWithCVPixelBuffer:image options:@{}];
            NSError* error = nil;
            if ([handler performRequests:@[request] error:&error]) ok = Shrink(request.results.firstObject.pixelBuffer);
            if (ok) { memcpy(work.head, told.bytes, sizeof work.head); work.deep = Measure(depth); }
        }
        CVPixelBufferRelease(image); if (depth) CVPixelBufferRelease(depth);
        os_unfair_lock_lock(&guard); if (ok) { ready = work; fresh = true; } busy = false; os_unfair_lock_unlock(&guard);
    });
    return 1;
}
// 0: nothing new, 1: a mask, 2: a mask and the depth. Every answer is given once.
extern "C" int LKFootTake(double* head, uint8_t* mask, float* depth) {
    os_unfair_lock_lock(&guard); int got = fresh ? ready.deep ? 2 : 1 : 0;
    if (got) { memcpy(head, ready.head, sizeof ready.head); memcpy(mask, ready.mask, sizeof ready.mask); if (got == 2) memcpy(depth, ready.depth, sizeof ready.depth); memset(ready.mask, 0, sizeof ready.mask); fresh = false; }
    os_unfair_lock_unlock(&guard); return got;
}
