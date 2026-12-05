namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Contract implemented by Kickstart2D character archetypes to expose
    /// kinematic properties to the Kickstart2D Kinematic Clearance Calculator.
    /// </summary>
    public interface IKickstartPlayer
    {
        float MoveSpeed { get; }
        float JumpForce { get; }
        float JumpDistance { get; }
        float DashDistance { get; }
    }
}
