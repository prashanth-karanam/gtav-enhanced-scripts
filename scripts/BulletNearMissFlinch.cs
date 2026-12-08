using System;
using GTA;
using GTA.Native;

public class BulletNearMissFlinch : Script
{
    
    private float detectionRadius;      
    private int cooldownMs;             
    private int selfFireSuppressionMs;  
    private float minShakeAmplitude;    
    private float maxShakeAmplitude;

    
    private int lastJerkTime = int.MinValue / 2;
    private int suppressUntil = int.MinValue / 2;
    private int lastHealth;
    private bool hasHealthBaseline;

    private readonly Random rng = new Random();

    public BulletNearMissFlinch()
    {
        LoadSettings();

        Tick += OnTick;
        Aborted += OnAborted;

        Interval = 0; 
    }

    private void LoadSettings()
    {
        
        detectionRadius = 3.0f;
        cooldownMs = 600;
        selfFireSuppressionMs = 250;
        minShakeAmplitude = 0.08f;
        maxShakeAmplitude = 0.22f;

        try
        {
            ScriptSettings settings = ScriptSettings.Load(@"scripts\BulletNearMissFlinch.ini");

            detectionRadius = settings.GetValue("Settings", "DetectionRadius", detectionRadius);
            cooldownMs = settings.GetValue("Settings", "CooldownMs", cooldownMs);
            selfFireSuppressionMs = settings.GetValue("Settings", "SelfFireSuppressionMs", selfFireSuppressionMs);
            minShakeAmplitude = settings.GetValue("Settings", "MinShakeAmplitude", minShakeAmplitude);
            maxShakeAmplitude = settings.GetValue("Settings", "MaxShakeAmplitude", maxShakeAmplitude);

            
            settings.SetValue("Settings", "DetectionRadius", detectionRadius);
            settings.SetValue("Settings", "CooldownMs", cooldownMs);
            settings.SetValue("Settings", "SelfFireSuppressionMs", selfFireSuppressionMs);
            settings.SetValue("Settings", "MinShakeAmplitude", minShakeAmplitude);
            settings.SetValue("Settings", "MaxShakeAmplitude", maxShakeAmplitude);
            settings.Save();
        }
        catch
        {
            
        }
    }

    private void OnTick(object sender, EventArgs e)
    {
        Ped player = Game.Player.Character;

        if (player == null || !player.Exists())
        {
            return;
        }

        if (player.IsDead || Game.IsLoading || Game.IsPaused)
        {
            hasHealthBaseline = false;
            return;
        }

        int now = Game.GameTime;

        
        if (player.IsShooting)
        {
            suppressUntil = now + selfFireSuppressionMs;
        }

        int currentHealth = player.Health;

        if (!hasHealthBaseline)
        {
            lastHealth = currentHealth;
            hasHealthBaseline = true;
            return;
        }

        bool tookDamageThisTick = currentHealth < lastHealth;
        lastHealth = currentHealth;

        if (now < suppressUntil)
        {
            return;
        }

        
        bool bulletNearby = Function.Call<bool>(
            Hash.IS_BULLET_IN_AREA,
            player.Position.X, player.Position.Y, player.Position.Z,
            detectionRadius,
            false);

        if (bulletNearby && !tookDamageThisTick)
        {
            if (now - lastJerkTime >= cooldownMs)
            {
                TriggerFlinch();
                lastJerkTime = now;
            }
        }
    }

    private void TriggerFlinch()
    {
        
        float amplitude = Lerp(minShakeAmplitude, maxShakeAmplitude, (float)rng.NextDouble());
        GameplayCamera.Shake(CameraShake.SmallExplosion, amplitude);
    }

    private void OnAborted(object sender, EventArgs e)
    {
        GameplayCamera.StopShaking(true);
    }

    private static float Lerp(float a, float b, float t)
    {
        return a + (b - a) * t;
    }
}
