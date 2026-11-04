namespace Ofuda.Enemies
{
    /// <summary>Enemy types (prototype Kind). The asset for each is Resources/Enemies/&lt;Kind&gt;.</summary>
    public enum EnemyKind { Swordsman, Thrower, Leaper, Monk, Boss }

    /// <summary>Answer to <see cref="Enemy.TakeHit"/>: the blade lands or is turned (poise rule, spec 4-4).</summary>
    public enum HitResult { Hit, Blocked }

    /// <summary>
    /// Options for <see cref="EnemyFactory.Spawn"/> (prototype spawnEnemy opts).
    /// <c>drop</c>: fall in from 7.2u above. <c>y</c>: feet height (default: floor below, else the player's).
    /// <c>idle</c>: start standing instead of running in ("enter").
    /// </summary>
    public struct SpawnOpts
    {
        public bool drop;
        public float? y;
        public bool idle;

        public SpawnOpts(bool drop = false, float? y = null, bool idle = false) { this.drop = drop; this.y = y; this.idle = idle; }
    }
}
