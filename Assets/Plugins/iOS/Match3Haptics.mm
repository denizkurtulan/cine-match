// Light, medium and heavy taps for Haptics.cs (HapticKind 1, 2, 3).
#import <UIKit/UIKit.h>

extern "C" void Match3Haptic(int style)
{
    UIImpactFeedbackStyle s = style >= 3 ? UIImpactFeedbackStyleHeavy
                            : style == 2 ? UIImpactFeedbackStyleMedium
                                         : UIImpactFeedbackStyleLight;
    UIImpactFeedbackGenerator *generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
    [generator impactOccurred];
}
