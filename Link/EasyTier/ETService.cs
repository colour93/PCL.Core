using PCL.Core.App;

namespace PCL.Core.Link.EasyTier;

[LifecycleService(LifecycleState.Exiting)]
public sealed class ETService() : GeneralService("easytier", "EasyTier 服务", false)
{
  public override void Start()
  {
  }

  public override void Stop()
  {
    ETController.Exit();
  }
}
