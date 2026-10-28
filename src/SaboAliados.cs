// Las balas atraviesan a los aliados (28-oct, Amor: «es bastante molesto que el escarabajo guardian tenga hitbox si es
// aliado: cuando le disparas, se come los proyectiles que deberian de darle al enemigo»). El juego ya no les hace dano,
// pero la bala se para en ellos. Aqui, una bala de un jugador no se para en nadie de su equipo (aliados, torretas,
// drones, el Escarabajo de la Glandula de la reina...): sigue hasta el enemigo. Solo balas (BulletAttack: Bandit,
// Commando, Railgunner...); los proyectiles con cuerpo (granadas, flechas fisicas) son otra cosa y no se tocan.
// Opcion del cfg: atravesar_aliados = si / no.

using HarmonyLib;
using RoR2;

namespace SaboRoR2
{
    public partial class Sabo
    {
        static bool atravesarAliados = true;

        void ParchearBalas()
        {
            new Harmony("gg.sabo.ror2.balas").Patch(AccessTools.Method(typeof(BulletAttack), "Fire"),
                new HarmonyMethod(typeof(Sabo), "AntesDeDisparar"));
            Logger.LogInfo("SABO: balas que atraviesan aliados: puesto");
        }

        static void AntesDeDisparar(BulletAttack __instance)
        {
            if (!atravesarAliados || __instance == null || __instance.owner == null) return;
            TeamIndex equipo = TeamComponent.GetObjectTeam(__instance.owner);
            if (equipo != TeamIndex.Player) return;
            var antes = __instance.filterCallback;
            if (antes == null) return;
            __instance.filterCallback = (BulletAttack ba, ref BulletAttack.BulletHit hit) =>
            {
                var hb = hit.hitHurtBox;
                if (hb != null && hb.healthComponent != null && hb.healthComponent.gameObject != ba.owner
                    && TeamComponent.GetObjectTeam(hb.healthComponent.gameObject) == equipo)
                    return false;          // la bala no se para en un aliado
                return antes(ba, ref hit);
            };
        }
    }
}
