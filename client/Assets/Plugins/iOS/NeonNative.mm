// Neon Shift native helpers for iOS: share sheet + haptics. Called from Native.cs via [DllImport("__Internal")].
#import <UIKit/UIKit.h>

extern UIViewController* UnityGetGLViewController();

extern "C" {

void NeonShareText(const char* text)
{
    NSString* s = [NSString stringWithUTF8String:text ? text : ""];
    UIViewController* root = UnityGetGLViewController();
    UIActivityViewController* vc = [[UIActivityViewController alloc] initWithActivityItems:@[s] applicationActivities:nil];
    // iPad needs an anchor for the popover
    vc.popoverPresentationController.sourceView = root.view;
    vc.popoverPresentationController.sourceRect = CGRectMake(root.view.bounds.size.width / 2, root.view.bounds.size.height / 2, 1, 1);
    [root presentViewController:vc animated:YES completion:nil];
}

void NeonHaptic(int style)
{
    UIImpactFeedbackStyle s = style == 0 ? UIImpactFeedbackStyleLight : style == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy;
    UIImpactFeedbackGenerator* g = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
    [g impactOccurred];
}

}
