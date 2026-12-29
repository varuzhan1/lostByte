#import <UIKit/UIKit.h>
#import <CoreHaptics/CoreHaptics.h>
#import <AudioToolbox/AudioToolbox.h>
extern "C" void LKSettings() {
    dispatch_async(dispatch_get_main_queue(), ^{
        NSURL* url = [NSURL URLWithString:UIApplicationOpenSettingsURLString];
        [[UIApplication sharedApplication] openURL:url options:@{} completionHandler:nil];
    });
}
// The number of this build, and whether it came from TestFlight.
extern "C" int LKBuild() { return [[[NSBundle mainBundle] objectForInfoDictionaryKey:@"CFBundleVersion"] intValue]; }
extern "C" int LKTester() { return [[[[NSBundle mainBundle] appStoreReceiptURL] lastPathComponent] isEqualToString:@"sandboxReceipt"] ? 1 : 0; }
// Everything below runs on the main thread. The engine and the generators live as long as the game:
// a generator that is released right after its command is often silent.
static CHHapticEngine* engine;
static id<CHHapticPatternPlayer> last;
static UIImpactFeedbackGenerator* taps[3];
static UINotificationFeedbackGenerator* notice;
static bool running;
static int state = 1;
static bool Start() {
    if (!CHHapticEngine.capabilitiesForHardware.supportsHaptics) { state = 0; return false; }
    NSError* error = nil;
    if (!engine) {
        engine = [[CHHapticEngine alloc] initAndReturnError:&error];
        if (!engine) { state = 4; NSLog(@"Haptics: %@", error); return false; }
        engine.playsHapticsOnly = YES;      // the sound of the game is not touched
        engine.autoShutdownEnabled = NO;
        engine.stoppedHandler = ^(CHHapticEngineStoppedReason reason) { dispatch_async(dispatch_get_main_queue(), ^{ running = false; }); };
        engine.resetHandler = ^{ dispatch_async(dispatch_get_main_queue(), ^{ running = false; Start(); }); };
    }
    if (!running) {
        running = [engine startAndReturnError:&error];
        state = running ? 2 : 4;
        if (!running) NSLog(@"Haptics: %@", error);
    }
    return running;
}
static CHHapticEvent* Event(CHHapticEventType type, double at, double length, float power, float sharp) {
    NSArray* p = @[[[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticIntensity value:power],
                   [[CHHapticEventParameter alloc] initWithParameterID:CHHapticEventParameterIDHapticSharpness value:sharp]];
    return length > 0 ? [[CHHapticEvent alloc] initWithEventType:type parameters:p relativeTime:at duration:length]
                      : [[CHHapticEvent alloc] initWithEventType:type parameters:p relativeTime:at];
}
// A bite: a sting, a buzz of a quarter of a second and a second sting. hard: 0 usual, 1 strong, 2 almost no health left.
static bool Bite(float power, int hard) {
    if (!Start()) return false;
    NSError* error = nil;
    CHHapticPattern* pattern = [[CHHapticPattern alloc] initWithEvents:@[
        Event(CHHapticEventTypeHapticTransient, 0, 0, power, 1),
        Event(CHHapticEventTypeHapticContinuous, .03, .19 + .05 * hard, power, .45f - .1f * hard),
        Event(CHHapticEventTypeHapticTransient, .24 + .05 * hard, 0, power, .8f)] parameters:@[] error:&error];
    last = pattern ? [engine createPlayerWithPattern:pattern error:&error] : nil;
    bool ok = last && [last startAtTime:CHHapticTimeImmediate error:&error];
    state = ok ? 3 : 4;
    if (!ok) { running = false; NSLog(@"Haptics: %@", error); }
    return ok;
}
extern "C" void LKHapticsStart() { dispatch_async(dispatch_get_main_queue(), ^{ Start(); }); }
extern "C" int LKHapticsState() { return state; }
extern "C" void LKImpact(int style, float power) {
    dispatch_async(dispatch_get_main_queue(), ^{
        float p = MIN(1, MAX(0, power));
        if (style >= 4 && style <= 6) {
            // The engine may have been stopped by a call or by the lock of the screen: one more try, then the plain buzz of the system.
            if (!Bite(p, style - 4) && !Bite(p, style - 4)) AudioServicesPlaySystemSound(kSystemSoundID_Vibrate);
            return;
        }
        if (style == 3) {
            if (!notice) notice = [[UINotificationFeedbackGenerator alloc] init];
            [notice notificationOccurred:UINotificationFeedbackTypeSuccess];
            return;
        }
        if (style < 0 || style > 2) return;
        if (!taps[style]) taps[style] = [[UIImpactFeedbackGenerator alloc] initWithStyle:(UIImpactFeedbackStyle)style];
        [taps[style] impactOccurredWithIntensity:p];
        [taps[style] prepare];
    });
}
extern "C" int LKThermal() { return (int)NSProcessInfo.processInfo.thermalState; }
extern "C" int LKCalm() { return UIAccessibilityIsReduceMotionEnabled() ? 1 : 0; }
