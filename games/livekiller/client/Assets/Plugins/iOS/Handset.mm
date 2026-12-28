#import <UIKit/UIKit.h>
extern "C" void LKSettings() {
    dispatch_async(dispatch_get_main_queue(), ^{
        NSURL* url = [NSURL URLWithString:UIApplicationOpenSettingsURLString];
        [[UIApplication sharedApplication] openURL:url options:@{} completionHandler:nil];
    });
}
extern "C" void LKImpact(int style, float power) {
    dispatch_async(dispatch_get_main_queue(), ^{
        if (style == 3) {
            [[[UINotificationFeedbackGenerator alloc] init] notificationOccurred:UINotificationFeedbackTypeSuccess];
            return;
        }
        // One generator of each kind: they are used many times in a match.
        static UIImpactFeedbackGenerator* taps[3];
        if (!taps[style]) taps[style] = [[UIImpactFeedbackGenerator alloc] initWithStyle:(UIImpactFeedbackStyle)style];
        [taps[style] impactOccurredWithIntensity:MIN(1, MAX(0, power))];
        [taps[style] prepare];
    });
}
extern "C" int LKThermal() { return (int)NSProcessInfo.processInfo.thermalState; }
