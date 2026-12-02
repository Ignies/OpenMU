// <copyright file="StarSmithDotEffect.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using System.Timers;
using MUnique.OpenMU.AttributeSystem;

/// <summary>
/// A burn, venom or wound of a constellation (Readme.md "PR 7b-2 contract"): damage every second while it lasts, on an
/// existing effect number so the client shows the usual state.
/// </summary>
public sealed class StarSmithDotEffect : MagicEffect
{
    private readonly Timer _damageTimer;

    /// <summary>
    /// Initializes a new instance of the <see cref="StarSmithDotEffect"/> class.
    /// </summary>
    /// <param name="definition">The definition.</param>
    /// <param name="duration">The duration.</param>
    /// <param name="attacker">The wearer who put it on.</param>
    /// <param name="owner">The target.</param>
    /// <param name="damagePerSecond">The damage a second.</param>
    /// <param name="poison">Whether it is poison damage (no reflection), else bleeding.</param>
    /// <param name="state">The state attribute it sets, e.g. is poisoned.</param>
    public StarSmithDotEffect(MagicEffectDefinition definition, TimeSpan duration, IAttacker attacker, IAttackable owner, float damagePerSecond, bool poison, AttributeDefinition state)
        : base(duration, definition, new ElementWithTarget(new ConstantElement(1), state))
    {
        this.Attacker = attacker;
        this.Owner = owner;
        this.DamagePerSecond = damagePerSecond;
        this.Poison = poison;
        this._damageTimer = new Timer(1000);
        this._damageTimer.Elapsed += this.OnDamageTimerElapsed;
        this._damageTimer.Start();
    }

    /// <summary>Gets the wearer who put it on.</summary>
    public IAttacker Attacker { get; }

    /// <summary>Gets the target.</summary>
    public IAttackable Owner { get; }

    /// <summary>Gets the damage a second.</summary>
    public float DamagePerSecond { get; }

    /// <summary>Gets a value indicating whether it is poison damage.</summary>
    public bool Poison { get; }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        this._damageTimer.Stop();
        this._damageTimer.Dispose();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "VSTHRD100:Avoid async void methods", Justification = "Catching all Exceptions.")]
    private async void OnDamageTimerElapsed(object? sender, ElapsedEventArgs e)
    {
        try
        {
            if (!this.Owner.IsAlive || this.IsDisposed || this.IsDisposing || this.DamagePerSecond < 1)
            {
                return;
            }

            var damage = (uint)this.DamagePerSecond;
            await (this.Poison ? this.Owner.ApplyPoisonDamageAsync(this.Attacker, damage) : this.Owner.ApplyBleedingDamageAsync(this.Attacker, damage)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            (this.Owner as ILoggerOwner)?.Logger.LogError(ex, "Error when applying the damage of a constellation effect");
        }
    }
}
