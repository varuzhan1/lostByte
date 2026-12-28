#import <UIKit/UIKit.h>
extern "C" void LKSettings() {
    dispatch_async(dispatch_get_main_queue(), ^{
        NSURL* url = [NSURL URLWithString:UIApplicationOpenSettingsURLString];
        [[UIApplication sharedApplication] openURL:url options:@{} completionHandler:nil];
    });
}
extern "C" void LKImpact(int strong) {
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackGenerator* tap = [[UIImpactFeedbackGenerator alloc]
            initWithStyle:strong ? UIImpactFeedbackStyleHeavy : UIImpactFeedbackStyleLight];
        [tap impactOccurred];
    });
}
extern "C" int LKThermal() { return (int)NSProcessInfo.processInfo.thermalState; }
