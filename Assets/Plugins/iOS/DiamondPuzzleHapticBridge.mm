#import <UIKit/UIKit.h>
#import <AudioToolbox/AudioToolbox.h>
#import <dispatch/dispatch.h>

static UIImpactFeedbackGenerator *DiamondPuzzleSoftGenerator;
static UIImpactFeedbackGenerator *DiamondPuzzleMediumGenerator;
static UINotificationFeedbackGenerator *DiamondPuzzleSuccessGenerator;

static void DiamondPuzzleRunOnMain(void (^action)(void))
{
    if ([NSThread isMainThread])
        action();
    else
        dispatch_async(dispatch_get_main_queue(), action);
}

static void DiamondPuzzlePrepareGenerators(void)
{
    if (@available(iOS 10.0, *))
    {
        if (DiamondPuzzleSoftGenerator == nil)
        {
            if (@available(iOS 13.0, *))
                DiamondPuzzleSoftGenerator = [[UIImpactFeedbackGenerator alloc]
                    initWithStyle:UIImpactFeedbackStyleSoft];
            else
                DiamondPuzzleSoftGenerator = [[UIImpactFeedbackGenerator alloc]
                    initWithStyle:UIImpactFeedbackStyleLight];
        }

        if (DiamondPuzzleMediumGenerator == nil)
            DiamondPuzzleMediumGenerator = [[UIImpactFeedbackGenerator alloc]
                initWithStyle:UIImpactFeedbackStyleHeavy];

        if (DiamondPuzzleSuccessGenerator == nil)
            DiamondPuzzleSuccessGenerator = [[UINotificationFeedbackGenerator alloc] init];

        [DiamondPuzzleSoftGenerator prepare];
        [DiamondPuzzleMediumGenerator prepare];
        [DiamondPuzzleSuccessGenerator prepare];
    }
}

extern "C"
{
    void DiamondPuzzle_HapticPrepare()
    {
        DiamondPuzzleRunOnMain(^{
            DiamondPuzzlePrepareGenerators();
        });
    }

    void DiamondPuzzle_HapticImpact(int strength)
    {
        DiamondPuzzleRunOnMain(^{
            if (@available(iOS 10.0, *))
            {
                DiamondPuzzlePrepareGenerators();
                UIImpactFeedbackGenerator *generator = strength <= 0
                    ? DiamondPuzzleSoftGenerator
                    : DiamondPuzzleMediumGenerator;
                [generator impactOccurred];
                [generator prepare];
            }
            else
            {
                AudioServicesPlaySystemSound(kSystemSoundID_Vibrate);
            }
        });
    }

    void DiamondPuzzle_HapticSuccess()
    {
        DiamondPuzzleRunOnMain(^{
            if (@available(iOS 10.0, *))
            {
                DiamondPuzzlePrepareGenerators();
                [DiamondPuzzleSuccessGenerator
                    notificationOccurred:UINotificationFeedbackTypeSuccess];
                [DiamondPuzzleSuccessGenerator prepare];
            }
            else
            {
                AudioServicesPlaySystemSound(kSystemSoundID_Vibrate);
            }
        });
    }
}
