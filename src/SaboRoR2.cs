// SABO para Risk of Rain 2 (chat sabo-live-ror2-megabonk-27oct): un plugin de BepInEx que SOLO MIRA
// y apunta lo que pasa en la partida, con su hora, en
//   %USERPROFILE%\AppData\LocalLow\Hopoo Games, LLC\Risk of Rain 2\sabo-eventos.jsonl
// (una linea JSON por hecho; se reescribe cada vez que arranca el juego, como el Player.log).
// No cambia nada de la partida: ni objetos, ni dano, ni red. Lo unico que toca es el campo de vision
// de la camara ("fov", 120 horizontales de serie) y el contorno de lo que se puede usar ("resaltar"),
// que a Amor le cuesta ver; los dos en BepInEx\config\gg.sabo.ror2.cfg. SABO Live lee ese fichero como lee el log
// (app\lectores\ror2_log.py).
//
// Hechos ("t" = hora real en ms UTC, "rt" = reloj de la run en s):
//   run      semilla, personaje, dificultad, artefactos
//   escena   nombre interno y el que ve el jugador, numero de escenario, bucle
//   tele     empieza a cargar / cargado / salida (y las montanas de ese teletransportador)
//   jefe     grupo de jefes derrotado (nombre)
//   baja     enemigo muerto por el jugador o sus aliados (nombre, elite, jefe)
//   muerte   el jugador muere (quien le mato)
//   objeto   cambia el inventario (objeto, cuantos tiene ahora, rareza) / equipo
//   estado   cada segundo: vida, nivel, oro, dificultad, carga del tele, y la hoja de la run
//            (bajas, dano hecho, dano recibido, curacion, oro cogido, elites, objetos)
//   fin      la run acaba (resultado)
// Lo del servidor (bajas, muerte) solo lo ve quien hace de anfitrion: en partida de otro, solo
// lo del propio jugador (estado, objetos, escena).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using RoR2;
using RoR2.Stats;
using UnityEngine;

namespace SaboRoR2
{
    [BepInPlugin("gg.sabo.ror2", "SABO QoL", "1.0.1")]
    public partial class Sabo : BaseUnityPlugin
    {
        StreamWriter fichero;
        float siguiente;
        Inventory inventario;
        int[] vistos = new int[0];
        int equipo = -1;
        float fov = 120f;          // horizontal, en grados (como Minecraft o Devil Daggers); 0 = no tocar
        bool resaltar = true;      // cofres, barriles, santuarios, balizas... con su contorno siempre puesto
        bool correr = true;        // (27-oct noche) correr siempre: sprint mientras se anda hacia delante
        bool fovFijo = true;       // el FOV no se abre al correr (los zooms de mira, como el de Railgunner, si)
        float siguienteMenu;
        // (27-oct noche) el sonido: Wwise trae el panoramizado de ALTAVOCES de serie (dos altavoces a +-30 grados: lo
        // de los lados y lo de detras se junta hacia el centro); con cascos, el de CASCOS separa izquierda y derecha
        bool audioCascos = true;
        string audioPuesto;
        // mantenerlas `reiniciarSeg` s en una run = run nueva con lo mismo; "no" = apagado. Con Ctrl delante: la R sola
        // es la especial y hay especiales que se mantienen (lanzallamas de Artificer, apuntar de Captain): sin Ctrl se
        // podria reiniciar sin querer (Amor, 27-oct)
        string reiniciarTecla = "LeftControl+R";
        float reiniciarSeg = 5f;
        float pulsadaDesde = -1f;
        bool reiniciando;
        string color = "amarillo"; // el del contorno: amarillo (el del juego), blanco o cian (el de SABO)
        static readonly Dictionary<string, Color> COLORES = new Dictionary<string, Color> {
            { "amarillo", new Color(1f, 0.84f, 0.2f) }, { "blanco", Color.white },
            { "cian", new Color(0x40 / 255f, 0xF2 / 255f, 0xFE / 255f) } };
        float siguienteResalte, siguienteCfg;
        DateTime cfgHora;          // la opcion se relee en caliente si el fichero cambia (cada 2 s)

        void Awake()
        {
#if SABO
            try
            {
                string ruta = System.IO.Path.Combine(Application.persistentDataPath, "sabo-eventos.jsonl");
                fichero = new StreamWriter(new FileStream(ruta, FileMode.Create, FileAccess.Write, FileShare.ReadWrite),
                                           new UTF8Encoding(false));
                fichero.AutoFlush = true;
            }
            catch (Exception e) { Logger.LogError("SABO: no puedo abrir el fichero: " + e.Message); return; }
#endif
            LeerOpciones();
            Seguro(ParchearBalas);
#if SABO
            try { AbrirOrdenes(); } catch (Exception e) { Logger.LogError("SABO: sin regalos: " + e.Message); }
#endif
            Camera.onPreCull += AntesDePintar;
            Escribir("inicio", "\"mod\":\"0.2.0\",\"juego\":" + Txt(Application.version));

#if SABO
            Run.onRunStartGlobal += r => Seguro(() => { ModoAlEmpezar(); AlEmpezar(r); });
#else
            Run.onRunStartGlobal += r => Seguro(() => AlEmpezar(r));
#endif
            Run.onRunDestroyGlobal += r => Seguro(() => Escribir("salir", ""));
            Run.onClientGameOverGlobal += (r, rep) => Seguro(() => AlAcabar(rep));
            Run.onClientGameOverGlobal += (r, rep) => { finVisto = true; botonReiniciar = null; };
            Run.onRunStartGlobal += r => { finVisto = false; botonReiniciar = null; };
#if SABO
            Stage.onStageStartGlobal += s => Seguro(() => { AlEscenario(s); ModoAlEscenario(s); });
#else
            Stage.onStageStartGlobal += s => Seguro(() => AlEscenario(s));
#endif
            TeleporterInteraction.onTeleporterBeginChargingGlobal += t => Seguro(() => Tele("carga", t));
            TeleporterInteraction.onTeleporterChargedGlobal += t => Seguro(() => Tele("cargado", t));
            TeleporterInteraction.onTeleporterFinishGlobal += t => Seguro(() => Tele("salida", t));
            BossGroup.onBossGroupDefeatedServer += g => Seguro(() => Escribir("jefe",
                "\"nombre\":" + Txt(g.bestObservedName) + ",\"sub\":" + Txt(g.bestObservedSubtitle)));
            GlobalEventManager.onCharacterDeathGlobal += d => Seguro(() => AlMorir(d));
            // logros, personajes, objetos y entradas del diario: todo lo que se desbloquea pasa por aqui (28-oct, Amor:
            // que cada run lleve lo que desbloqueo)
            UserProfile.onUnlockableGranted += (p, u) => Seguro(() => AlDesbloquear(u));
        }

        void AlDesbloquear(UnlockableDef u)
        {
            if (u == null) return;
            var a = AchievementManager.GetAchievementDefFromUnlockable(u.cachedName);
            Escribir("desbloqueo", "\"id\":" + Txt(u.cachedName) + ",\"nombre\":" + Txt(Language.GetString(u.nameToken))
                + ",\"logro\":" + Txt(a != null ? a.identifier : null)
                + ",\"logro_nombre\":" + Txt(a != null ? Language.GetString(a.nameToken) : null));
        }

        void OnDestroy() { Camera.onPreCull -= AntesDePintar; try { if (fichero != null) fichero.Dispose(); } catch { } }

        void Update()
        {
            if (Time.unscaledTime >= siguienteCfg)
            {
                siguienteCfg = Time.unscaledTime + 2f;
                try { if (File.GetLastWriteTimeUtc(RutaCfg()) != cfgHora) LeerOpciones(); } catch { }
            }
            // menus: fuera de una run o en pausa (RoR2 pinta su propio cursor: Cursor.visible es false tambien en los
            // menus), cada 0,1 s para que los controles salgan casi a la vez que los del juego
            if ((Run.instance == null || Time.timeScale < 0.01f) && Time.unscaledTime >= siguienteMenu)
            {
                // (27-oct noche) era cada 0,1 s y el raton daba saltos en el menu: buscar en toda la escena es caro
                siguienteMenu = Time.unscaledTime + 0.5f;
                Seguro(MenuFov);
#if SABO
                if (Run.instance == null) Seguro(BotonMenu);
#endif
            }
            if (resaltar && Time.unscaledTime >= siguienteResalte)
            {
                siguienteResalte = Time.unscaledTime + 0.5f;
                Seguro(Resaltar);
            }
#if SABO
            Seguro(Regalos);
#endif
            Seguro(BotonReiniciarFin);
            if (fichero == null || Run.instance == null || Time.unscaledTime < siguiente) return;
            siguiente = Time.unscaledTime + 1f;
            Seguro(Estado);
        }

        // ------------------------------------------------------------ hechos

        void AlEmpezar(Run r)
        {
            var sb = new StringBuilder();
            sb.Append("\"semilla\":\"").Append(r.seed.ToString(CultureInfo.InvariantCulture)).Append('"');
            var dif = DifficultyCatalog.GetDifficultyDef(r.selectedDifficulty);
            sb.Append(",\"dificultad\":").Append(Txt(dif != null ? Language.GetString(dif.nameToken) : null));
            sb.Append(",\"artefactos\":[");
            bool primero = true;
            if (RunArtifactManager.instance != null)
                for (int i = 0; i < ArtifactCatalog.artifactCount; i++)
                {
                    var a = ArtifactCatalog.GetArtifactDef((ArtifactIndex)i);
                    if (a == null || !RunArtifactManager.instance.IsArtifactEnabled(a)) continue;
                    if (!primero) sb.Append(',');
                    sb.Append(Txt(a.cachedName));
                    primero = false;
                }
            sb.Append(']');
            inventario = null;
            vistos = new int[0];
            equipo = -1;
            Escribir("run", sb.ToString());
        }

        void AlEscenario(Stage s)
        {
            var d = s != null ? s.sceneDef : null;
            if (d == null || Run.instance == null) return;
            Escribir("escena", "\"id\":" + Txt(d.cachedName) + ",\"nombre\":" + Txt(Language.GetString(d.nameToken))
                + ",\"clase\":" + Txt(d.sceneType.ToString()) + ",\"completados\":" + Run.instance.stageClearCount
                + ",\"bucle\":" + Run.instance.loopClearCount);
        }

        void Tele(string que, TeleporterInteraction t)
        {
            Escribir("tele", "\"que\":" + Txt(que) + ",\"montanas\":" + (t != null ? t.shrineBonusStacks : 0));
        }

        void AlMorir(DamageReport d)
        {
            if (d == null || d.victimBody == null) return;
            var yo = Yo();
            if (yo != null && d.victimMaster == yo)
            {
                Escribir("muerte", "\"por\":" + Txt(Nombre(d.attackerBody)) + ",\"cuerpo\":" + Txt(Cuerpo(d.attackerBody)));
                return;
            }
            if (yo == null || d.attackerMaster == null) return;
            var m = d.attackerMaster;
            bool mio = m == yo || (m.minionOwnership != null && m.minionOwnership.ownerMaster == yo);
            if (!mio || d.victimTeamIndex == TeamIndex.Player) return;
            Escribir("baja", "\"cuerpo\":" + Txt(Cuerpo(d.victimBody)) + ",\"nombre\":" + Txt(Nombre(d.victimBody))
                + ",\"elite\":" + (d.victimIsElite ? "true" : "false") + ",\"jefe\":" + (d.victimIsBoss ? "true" : "false")
                + ",\"aliado\":" + (m == yo ? "false" : "true"));
        }

        void AlAcabar(RunReport rep)
        {
            var fin = rep != null ? rep.gameEnding : null;
            Escribir("fin", "\"final\":" + Txt(fin != null ? fin.cachedName : null)
                + ",\"gana\":" + (fin != null && fin.isWin ? "true" : "false"));
            Estado();
        }

        void Estado()
        {
            var yo = Yo();
            if (yo == null) return;
            MirarInventario(yo.inventory);
            var b = yo.GetBody();
            var sb = new StringBuilder();
            if (b != null && b.healthComponent != null)
                sb.Append("\"vida\":").Append(N(b.healthComponent.combinedHealth)).Append(",\"vidamax\":")
                  .Append(N(b.healthComponent.fullCombinedHealth)).Append(",\"vivo\":")
                  .Append(b.healthComponent.alive ? "true" : "false").Append(',');
            sb.Append("\"nivel\":").Append(b != null ? N(b.level) : "null");
            sb.Append(",\"oro\":").Append(yo.money);
            sb.Append(",\"personaje\":").Append(Txt(b != null ? Nombre(b) : null));
            sb.Append(",\"dificultad\":").Append(N(Run.instance.difficultyCoefficient));
            var t = TeleporterInteraction.instance;
            if (t != null)
                sb.Append(",\"tele\":").Append(N(t.chargeFraction)).Append(",\"montanas\":").Append(t.shrineBonusStacks);
            var ps = yo.playerStatsComponent;
            if (ps != null && ps.currentStats != null)
            {
                var h = ps.currentStats;
                sb.Append(",\"hoja\":{")
                  .Append("\"bajas\":").Append(h.GetStatValueULong(StatDef.totalKills))
                  .Append(",\"elites\":").Append(h.GetStatValueULong(StatDef.totalEliteKills))
                  .Append(",\"dano\":").Append(h.GetStatValueULong(StatDef.totalDamageDealt))
                  .Append(",\"dano_max\":").Append(h.GetStatValueULong(StatDef.highestDamageDealt))
                  .Append(",\"recibido\":").Append(h.GetStatValueULong(StatDef.totalDamageTaken))
                  .Append(",\"curado\":").Append(h.GetStatValueULong(StatDef.totalHealthHealed))
                  .Append(",\"oro\":").Append(h.GetStatValueULong(StatDef.goldCollected))
                  .Append(",\"objetos\":").Append(h.GetStatValueULong(StatDef.totalItemsCollected))
                  .Append(",\"compras\":").Append(h.GetStatValueULong(StatDef.totalPurchases))
                  .Append('}');
            }
            Escribir("estado", sb.ToString());
        }

        void MirarInventario(Inventory inv)
        {
            if (inv == null) return;
            if (inv != inventario) { inventario = inv; vistos = new int[ItemCatalog.itemCount]; }
            if (vistos.Length != ItemCatalog.itemCount) Array.Resize(ref vistos, ItemCatalog.itemCount);
            for (int i = 0; i < vistos.Length; i++)
            {
                int n = inv.GetItemCountEffective((ItemIndex)i);
                if (n == vistos[i]) continue;
                var d = ItemCatalog.GetItemDef((ItemIndex)i);
                vistos[i] = n;
                if (d == null || d.hidden) continue;
                Escribir("objeto", "\"id\":" + Txt(d.name) + ",\"nombre\":" + Txt(Language.GetString(d.nameToken))
                    + ",\"cuantos\":" + n + ",\"rareza\":" + Txt(d.tier.ToString()));
            }
            int eq = (int)inv.currentEquipmentIndex;
            if (eq != equipo)
            {
                equipo = eq;
                var e = EquipmentCatalog.GetEquipmentDef(inv.currentEquipmentIndex);
                Escribir("equipo", "\"id\":" + Txt(e != null ? e.name : null)
                    + ",\"nombre\":" + Txt(e != null ? Language.GetString(e.nameToken) : null));
            }
        }

        // ------------------------------------------------------------ correr siempre

        // El juego no lo trae: el sprint se activa con su tecla y se corta solo (al dejar de ir hacia delante o al
        // usar una habilidad que lo cancela). Aqui, despues de que el juego haya leido la entrada (LateUpdate), si el
        // jugador anda hacia delante (como pide el juego para seguir corriendo: angulo con la mira de menos de 60)
        // y no tiene pulsada ninguna habilidad, se le pone a correr. Las habilidades que lo cortan lo cortan; al
        // soltarlas vuelve solo. Solo en el cuerpo del propio jugador; nada de memoria ni de otros procesos.
        // (27-oct noche) mantener una tecla N s en una run = run nueva con el mismo personaje y reglas: "run_end" (vuelve
        // a la sala de antes de la run) y, en cuanto esta la sala, "pregame_start_run". Solo si es el anfitrion (o solo).
        void Reiniciar()
        {
            if (reiniciando)
            {
                if (Run.instance == null && PreGameController.instance != null)
                {
                    reiniciando = false;
                    RoR2.Console.instance.SubmitCmd(null, "pregame_start_run");
                    Logger.LogInfo("SABO: run nueva");
                }
                return;
            }
            if (Run.instance == null || reiniciarTecla == null || reiniciarTecla.ToLowerInvariant() == "no") { pulsadaDesde = -1f; return; }
            bool todas = true;
            foreach (var parte in reiniciarTecla.Split('+'))
            {
                KeyCode k;
                try { k = (KeyCode)Enum.Parse(typeof(KeyCode), parte.Trim(), true); } catch { pulsadaDesde = -1f; return; }
                if (!Input.GetKey(k)) { todas = false; break; }
            }
            if (!todas) { pulsadaDesde = -1f; return; }
            if (pulsadaDesde < 0f) { pulsadaDesde = Time.unscaledTime; return; }
            if (Time.unscaledTime - pulsadaDesde < reiniciarSeg) return;
            pulsadaDesde = -1f;
            if (!UnityEngine.Networking.NetworkServer.active) { Logger.LogInfo("SABO: reiniciar solo como anfitrion"); return; }
            Logger.LogInfo("SABO: reinicio la run (" + reiniciarTecla + " " + reiniciarSeg + " s)");
            EmpezarReinicio();
        }

        void EmpezarReinicio()
        {
            if (reiniciando || Run.instance == null || !UnityEngine.Networking.NetworkServer.active) return;
            reiniciando = true;
#if SABO
            modoSabo = arenaActiva;        // la run nueva sigue siendo SABO.GG RUN si esta lo era
#endif
            RoR2.Console.instance.SubmitCmd(null, "run_end");
        }

        // (28-oct, Amor) en las estadisticas de despues de morir, un boton «Reiniciar» al lado de «Continuar»: run nueva
        // con lo mismo, sin pasar por el menu. Se busca solo tras el fin de la run (no en cada vuelta)
        bool finVisto;
        GameObject botonReiniciar;
        float siguienteFin;
        RoR2.UI.MPButton continuar;

        void BotonReiniciarFin()
        {
            if (!finVisto) return;
            // (28-oct, Amor: «aparece despues del de continuar, puedes hacer que aparezcan a la vez?») sigue a Continuar:
            // se ve y se puede pulsar cuando el lo hace
            if (botonReiniciar != null)
            {
                if (continuar != null)
                {
                    if (botonReiniciar.activeSelf != continuar.gameObject.activeSelf) botonReiniciar.SetActive(continuar.gameObject.activeSelf);
                    var hb = botonReiniciar.GetComponent<RoR2.UI.HGButton>();
                    if (hb != null && hb.interactable != continuar.interactable) hb.interactable = continuar.interactable;
                }
                return;
            }
            var panel = UnityEngine.Object.FindObjectOfType<RoR2.UI.GameEndReportPanelController>();
            if (panel == null || panel.continueButton == null) return;
            var cont = panel.continueButton;
            continuar = cont;
            botonReiniciar = UnityEngine.Object.Instantiate(cont.gameObject, cont.transform.parent);
            botonReiniciar.name = "SaboReiniciar";
            botonReiniciar.transform.SetSiblingIndex(cont.transform.GetSiblingIndex());
            var l = botonReiniciar.GetComponentInChildren<RoR2.UI.LanguageTextMeshController>();
            bool en = Language.currentLanguageName != null && !Language.currentLanguageName.StartsWith("es");
            if (l != null) l.token = en ? "Restart (SABO)" : "Reiniciar (SABO)";
            var b = botonReiniciar.GetComponent<RoR2.UI.HGButton>();
            b.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            b.onClick.AddListener(() => { Logger.LogInfo("SABO: reiniciar desde las estadisticas"); EmpezarReinicio(); });
            Logger.LogInfo("SABO: boton Reiniciar en las estadisticas");
        }

        void Audio()
        {
            string quiero = audioCascos ? "cascos" : "altavoces";
            if (audioPuesto == quiero) return;
            var res = AkSoundEngine.SetPanningRule(audioCascos ? AkPanningRule.AkPanningRule_Headphones : AkPanningRule.AkPanningRule_Speakers);
            if (res == AKRESULT.AK_Success) { audioPuesto = quiero; Logger.LogInfo("SABO: audio en modo " + quiero); }
        }

        void LateUpdate()
        {
            if (Time.frameCount % 120 == 0) Seguro(Audio);
            Seguro(Reiniciar);
            if (!correr || Run.instance == null) return;
            Seguro(Correr);
        }

        // (27-oct noche) con el Bandit corria y paraba sin parar: el juego le quita el sprint (al disparar o recargar la
        // escopeta, cartucho a cartucho) y el mod se lo devolvia en el frame siguiente. Ahora, si el juego lo corta,
        // se espera antes de volver a correr: 0,25 s, el doble cada corte seguido (tope 2 s), y vuelve a 0 cuando un
        // sprint dura mas de 1,5 s. Cada corte se apunta en el log (tope 200) con el estado del arma, para saber quien.
        bool puseSprint;
        float sprintDesde, esperaSprint;
        int cortes, cortesApuntados;
        float ultimaHabilidad = -10f;
        float ultimaNoPrincipal = -10f;
        // (27-oct noche) el Bandit sigue corriendo y parando y el log no veia ni un corte: se cuenta, frame a frame, si
        // corre y, si no, por que (cada 5 s una linea, solo si ha andado)
        readonly Dictionary<string, int> porQue = new Dictionary<string, int>();
        float siguienteResumen;

        void Contar(string que)
        {
            int n; porQue.TryGetValue(que, out n); porQue[que] = n + 1;
            if (Time.unscaledTime < siguienteResumen) return;
            siguienteResumen = Time.unscaledTime + 5f;
            int total = 0, quieto;
            foreach (var kv in porQue) total += kv.Value;
            porQue.TryGetValue("quieto", out quieto);
            if (total - quieto > 30)
            {
                var sb = new StringBuilder("SABO: sprint en 5 s:");
                foreach (var kv in porQue) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
                Logger.LogInfo(sb.ToString());
            }
            porQue.Clear();
        }

        readonly Dictionary<EntityStateMachine, object[]> estadoDesde = new Dictionary<EntityStateMachine, object[]>();

        string enCurso;

        readonly HashSet<string> habilidadesVistas = new HashSet<string>();

        // una vez por habilidad: sus marcas de sprint, para comprobar la regla con cada personaje sin adivinar
        void ApuntarHabilidades(SkillLocator sl)
        {
            if (sl == null) return;
            foreach (var g in new[] { sl.primary, sl.secondary, sl.utility, sl.special })
            {
                if (g == null || g.skillDef == null || !habilidadesVistas.Add(g.skillDef.skillName ?? "?")) continue;
                var d = g.skillDef;
                Logger.LogInfo("SABO: habilidad " + d.skillName + ": se cancela al correr " + d.canceledFromSprinting
                    + ", corta el sprint " + d.cancelSprintingOnActivation + ", obliga a correr " + d.forceSprintDuringState);
            }
        }

        static bool CortaAlUsar(GenericSkill g)
        {
            return g != null && g.skillDef != null && g.skillDef.cancelSprintingOnActivation;
        }

        static bool SeCancela(GenericSkill g)
        {
            return g != null && g.skillDef != null && g.skillDef.canceledFromSprinting;
        }

        static bool EsPrincipal(CharacterBody b, EntityStates.EntityState st)
        {
            var sl = b.skillLocator;
            var p = sl != null ? sl.primary : null;
            var d = p != null ? p.skillDef : null;
            return d != null && d.activationState.stateType == st.GetType();
        }

        bool HabilidadEnCurso(CharacterBody b, float ahora)
        {
            bool alguna = false;
            foreach (var m in b.GetComponents<EntityStateMachine>())
            {
                if (m == null || m.state == null || m.customName == "Body") continue;
                var st = m.state;
                object[] d;
                if (!estadoDesde.TryGetValue(m, out d) || !ReferenceEquals(d[0], st)) { d = new object[] { st, ahora }; estadoDesde[m] = d; }
                if (st is EntityStates.Idle) continue;
                // (27-oct noche) lo que el propio juego deja interrumpir con cualquier cosa (Any: guardar el
                // revolver tras la R del Bandit, animaciones de salida) no frena el sprint; el disparo, si
                if (st.GetMinimumInterruptPriority() == EntityStates.InterruptPriority.Any) continue;
                // el disparo principal no frena (a mano se dispara y se entra en carrera al momento, Amor 27-oct); solo
                // las habilidades con animacion (secundaria, utilidad, especial: la R del Bandit)
                if (ahora - (float)d[1] > 3f) continue;
                alguna = true;
                enCurso = st.GetType().Name;
            }
            if (estadoDesde.Count > 64) estadoDesde.Clear();
            return alguna;
        }

        void Correr()
        {
            var yo = Yo();
            var b = yo != null ? yo.GetBody() : null;
            if (b == null || !b.hasEffectiveAuthority) return;
            var ib = b.inputBank;
            if (ib == null) return;
            // la marca va antes de cualquier return (tambien si ya corre: la R cancela el sprint y luego hay que esperar).
            // (27-oct noche, regla del juego para los 30+ personajes) solo cuentan las habilidades que el juego marca
            // canceledFromSprinting: las que correr cancelaria. La recarga, el disparo normal o una que no se cancela
            // al correr no frenan; asi no hay que probar personaje a personaje
            var sl = b.skillLocator;
            ApuntarHabilidades(sl);
            if (sl != null && ((ib.skill1.down && SeCancela(sl.primary)) || (ib.skill2.down && SeCancela(sl.secondary))
                || (ib.skill3.down && SeCancela(sl.utility)) || (ib.skill4.down && SeCancela(sl.special))))
                ultimaNoPrincipal = Time.unscaledTime;
            // (27-oct noche) caminar: mientras se mantiene la tecla de correr, se anda (sin sprint)
            // caminar = la TECLA de correr de verdad (Rewired, accion 18 del juego). inputBank.sprint NO vale: el juego
            // lo marca pulsado tambien cuando el cuerpo ya corre, y con el el mod se cortaba su propio sprint en bucle
            // (medido el 27-oct: 217 frames de «caminar» en 5 s sin tocar la tecla)
            var u = LocalUserManager.GetFirstLocalUser();
            bool tecla = u != null && u.inputPlayer != null && u.inputPlayer.GetButton(18);
            if (tecla) { if (b.isSprinting) b.isSprinting = false; puseSprint = false; Contar("tecla_caminar"); return; }
            if (b.isSprinting) { Contar("corriendo"); return; }
            float ahora = Time.unscaledTime;
            if (puseSprint)
            {
                // lo puse yo y ya no esta: lo corto el juego
                puseSprint = false;
                if (ahora - sprintDesde > 1.5f) cortes = 0;
                bool porHabilidad = ahora - ultimaHabilidad < 0.3f || ib.skill1.down || ib.skill2.down || ib.skill3.down || ib.skill4.down;
                // (27-oct noche) disparar cortaba y la espera crecia hasta 1 s (Artificer: 6919 frames esperando en una run)
                esperaSprint = porHabilidad ? ahora : ahora + Mathf.Min(0.5f, 0.1f * Mathf.Pow(2f, cortes));
                if (!porHabilidad) cortes++;
                if (cortesApuntados < 200)
                {
                    cortesApuntados++;
                    var arma = EntityStateMachine.FindByCustomName(b.gameObject, "Weapon");
                    var cuerpo = EntityStateMachine.FindByCustomName(b.gameObject, "Body");
                    Logger.LogInfo("SABO: el juego corta el sprint tras " + (ahora - sprintDesde).ToString("0.00", CultureInfo.InvariantCulture)
                        + " s (arma " + (arma != null && arma.state != null ? arma.state.GetType().Name : "?")
                        + ", cuerpo " + (cuerpo != null && cuerpo.state != null ? cuerpo.state.GetType().Name : "?") + "; espero "
                        + (esperaSprint - ahora).ToString("0.00", CultureInfo.InvariantCulture) + " s)");
                }
            }
            if (ahora < esperaSprint) { Contar("espera_corte"); return; }
            Vector3 m = ib.moveVector;
            m.y = 0f;
            if (m.sqrMagnitude < 0.01f) { Contar("quieto"); return; }
            // la mira entera, como el juego (con la mira muy arriba o abajo el juego corta el sprint: antes se
            // proyectaba al suelo y el mod ponia a correr para que el juego lo quitara al momento)
            Vector3 a = ib.aimDirection;
            if (a.sqrMagnitude < 0.0001f || Vector3.Dot(m.normalized, a.normalized) < 0.5f) { Contar("no_adelante"); return; }
            // (28-oct, Amor: «la cazadora al tirar el click derecho deja de correr a no ser que deje de disparar») antes
            // CUALQUIER habilidad pulsada paraba el sprint solo; la Cazadora dispara corriendo en el juego normal. Ahora
            // solo las que el juego marca cancelSprintingOnActivation (usarla corta el sprint: las del Bandit, si)
            if (sl != null && ((ib.skill1.down && CortaAlUsar(sl.primary)) || (ib.skill2.down && CortaAlUsar(sl.secondary))
                || (ib.skill3.down && CortaAlUsar(sl.utility)) || (ib.skill4.down && CortaAlUsar(sl.special))))
            { ultimaHabilidad = ahora; Contar("habilidad"); return; }
            // tras usar una habilidad, 0,1 s sin correr solo (1 s y 0,35 s tardaban en arrancar, Amor 27-oct): el Bandit dispara a toques y entre toque y toque el mod le
            // volvia a poner a correr y el juego se lo quitaba al siguiente (27-oct noche)
            if (ahora - ultimaHabilidad < 0.1f) { Contar("tras_habilidad"); return; }
            // (27-oct noche) ni mejor ni peor que a mano: mientras una habilidad se ESTA ejecutando (cualquier maquina
            // de estados del cuerpo que no sea la de andar y no este en Idle), no se corre solo. La R del Bandit sigue
            // disparando tras soltar la tecla y el sprint se la cortaba. Un estado que dura mas de 3 s (posturas que no
            // acaban) no cuenta, para no quedarse sin correr.
            // (27-oct noche) solo justo despues de usar secundaria, utilidad o especial, y hasta que acabe (tope 3 s):
            // la recarga del Bandit tambien es una fase que no se interrumpe, pero a mano se corre recargando
            if (ahora - ultimaNoPrincipal < 3f)
            {
                if (HabilidadEnCurso(b, ahora)) { Contar("en_curso:" + enCurso); return; }
                ultimaNoPrincipal = -10f;
            }
            b.isSprinting = true;
            Contar(b.isSprinting ? "pongo" : "pongo_y_no_queda");
            puseSprint = true;
            sprintDesde = Time.unscaledTime;
        }

        // ------------------------------------------------------------ el FOV, de verdad

        // (27-oct noche) poner baseFov NO cambiaba nada: el juego calcula el fov de la camara cada frame con los
        // parametros de cada personaje (60 de serie, mas el del sprint) y lo escribe en la Camera. Ahora se toca la
        // Camera justo antes de pintarse (Camera.onPreCull, lo ultimo), escalando lo que el juego haya puesto: el
        // de serie (60 vertical, ~91 horizontal a 16:9) pasa a `fov` horizontal y el del sprint se escala igual.
        // Si el juego no reescribio la camara desde la ultima vez, se parte del que tenia (no se acumula).
        readonly Dictionary<int, float[]> fovCam = new Dictionary<int, float[]>();   // id -> {el del juego, el mio}
        float siguienteFovLog;

        void AntesDePintar(Camera cam)
        {
            if (cam == null || fov < 60f || fov > 170f) return;
            CameraRigController rig = null;
            foreach (var c in CameraRigController.readOnlyInstancesList)
                if (c != null && c.sceneCam == cam) { rig = c; break; }
            if (rig == null) return;
            int id = cam.GetInstanceID();
            float[] f;
            float juego = cam.fieldOfView;
            if (fovCam.TryGetValue(id, out f) && Mathf.Abs(juego - f[1]) < 0.001f) juego = f[0];
            float delJuego = juego;
            if (fovFijo && juego > rig.baseFov) juego = rig.baseFov;
            float asp = Mathf.Max(0.5f, cam.aspect);
            // vertical que daria `fov` horizontal en esta pantalla, frente a los 60 verticales de serie
            float meta = 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / asp);
            float k = Mathf.Tan(meta * 0.5f) / Mathf.Tan(30f * Mathf.Deg2Rad);
            float nuevo = Mathf.Min(175f, 2f * Mathf.Atan(Mathf.Tan(juego * 0.5f * Mathf.Deg2Rad) * k) * Mathf.Rad2Deg);
            cam.fieldOfView = nuevo;
            fovCam[id] = new[] { delJuego, nuevo };
            if (Time.unscaledTime >= siguienteFovLog)
            {
                siguienteFovLog = Time.unscaledTime + 10f;
                Logger.LogInfo("SABO: fov camara " + cam.name + ": el juego " + juego.ToString("0.#", CultureInfo.InvariantCulture)
                    + " vertical -> " + nuevo.ToString("0.#", CultureInfo.InvariantCulture) + " vertical (aspecto "
                    + asp.ToString("0.###", CultureInfo.InvariantCulture) + ", " + Screen.width + "x" + Screen.height
                    + ", horizontal " + (2f * Mathf.Atan(Mathf.Tan(nuevo * 0.5f * Mathf.Deg2Rad) * asp) * Mathf.Rad2Deg).ToString("0.#", CultureInfo.InvariantCulture)
                    + ", baseFov " + rig.baseFov.ToString("0.#", CultureInfo.InvariantCulture) + ")");
            }
        }

        // ------------------------------------------------------------ el FOV en Opciones

        bool registrado, registrando;
        bool contornosApagados;
        string controlesVistos = "";

        // el juego guarda sus opciones como convars y sus controles leen y escriben por el nombre: se registran
        // "sabo_fov" y "sabo_contorno" (los guarda nuestro cfg, no el del juego) y, con un menu abierto (cursor a la
        // vista), se ponen dos controles de flechas copiados del de "hud_scale" (Escala del HUD) debajo de el
        void MenuFov()
        {
            if (!registrado && RoR2.Console.instance != null)
            {
                var m = typeof(RoR2.Console).GetMethod("RegisterConVarInternal",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (m == null) { registrado = true; Logger.LogWarning("SABO: sin RegisterConVarInternal"); return; }
                registrando = true;
                m.Invoke(RoR2.Console.instance, new object[] { new SaboConVar("sabo_fov", () => fov.ToString("0", CultureInfo.InvariantCulture), v => {
                    float f; if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) PonerFov(f); }) });
                m.Invoke(RoR2.Console.instance, new object[] { new SaboConVar("sabo_contorno", () => color, v => {
                    if (COLORES.ContainsKey(v)) { color = v; GuardarOpciones(); } }) });
                m.Invoke(RoR2.Console.instance, new object[] { new SaboConVar("sabo_correr", () => correr ? "1" : "0", v => {
                    if (v == "0" || v == "1") { correr = v == "1"; GuardarOpciones(); } }) });
                m.Invoke(RoR2.Console.instance, new object[] { new SaboConVar("sabo_fov_fijo", () => fovFijo ? "1" : "0", v => {
                    if (v == "0" || v == "1") { fovFijo = v == "1"; GuardarOpciones(); } }) });
                m.Invoke(RoR2.Console.instance, new object[] { new SaboConVar("sabo_audio", () => audioCascos ? "1" : "0", v => {
                    if (v == "0" || v == "1") { audioCascos = v == "1"; audioPuesto = null; GuardarOpciones(); } }) });
                m.Invoke(RoR2.Console.instance, new object[] { new SaboConVar("sabo_recomendado", () => SonLosDeAmor() ? "amor" : "propios", v => {
                    if (v == "amor" && !registrando) PonerLosDeAmor(); }) });
                registrando = false;
                registrado = true;
            }
            if (!registrado) return;
            bool en = Language.currentLanguageName == "en";
            var lang = Language.currentLanguage;
            if (lang != null)
            {
                lang.SetStringByToken("SABO_FOV", en ? "Field of view (SABO)" : "Campo de visión (SABO)");
                lang.SetStringByToken("SABO_CONTORNO", en ? "Outline colour (SABO)" : "Color del contorno (SABO)");
                lang.SetStringByToken("SABO_C_amarillo", en ? "Yellow" : "Amarillo");
                lang.SetStringByToken("SABO_C_blanco", en ? "White" : "Blanco");
                lang.SetStringByToken("SABO_C_cian", en ? "SABO cyan" : "Cian SABO");
                lang.SetStringByToken("SABO_CORRER", en ? "Always sprint (SABO)" : "Correr siempre (SABO)");
                lang.SetStringByToken("SABO_FOVFIJO", en ? "Fixed FOV while sprinting (SABO)" : "FOV fijo al correr (SABO)");
                lang.SetStringByToken("SABO_SENS", en ? "Lower sensitivity while sprinting" : "Menos sensibilidad al correr");
                lang.SetStringByToken("SABO_B_1", en ? "On" : "Sí");
                lang.SetStringByToken("SABO_B_0", en ? "Off" : "No");
                lang.SetStringByToken("SABO_TAB", "SABO.GG");
                lang.SetStringByToken("SABO_RECOMENDADO", en ? "Recommended settings (Amor)" : "Ajustes recomendados (Amor)");
                lang.SetStringByToken("SABO_R_propios", en ? "Mine" : "Los míos");
                lang.SetStringByToken("SABO_R_amor", en ? "Amor's" : "Los de Amor");
                lang.SetStringByToken("SABO_AUDIO", en ? "Headphone audio (SABO)" : "Sonido para cascos (SABO)");
                for (int g = 60; g <= 170; g += 10) lang.SetStringByToken("SABO_G_" + g, g + "°");
            }
            // (27-oct noche, Amor) una pestana propia «SABO.GG» junto a las del juego, copia de la de Video, con
            // solo nuestros ajustes; los controles se copian del de Escala del HUD (un CarouselController)
            foreach (var nav in UnityEngine.Object.FindObjectsOfType<RoR2.UI.HGHeaderNavigationController>())
            {
                if (nav == null || nav.headers == null) continue;
                bool ya = false;
                int video = -1;
                RoR2.UI.CarouselController hud = null;
                for (int i = 0; i < nav.headers.Count; i++)
                {
                    var hd = nav.headers[i];
                    if (hd.headerName == "SABO") ya = true;
                    if (hd.headerRoot == null) continue;
                    foreach (var cc in hd.headerRoot.GetComponentsInChildren<RoR2.UI.CarouselController>(true))
                        if (cc != null && cc.settingName == "hud_scale") { video = i; hud = cc; }
                }
                if (ya || video < 0) continue;
                CrearPestana(nav, video, hud);
            }
        }

        void CrearPestana(RoR2.UI.HGHeaderNavigationController nav, int video, RoR2.UI.CarouselController hudVideo)
        {
            var v = nav.headers[video];
            // la caja de la pestana: copia de la de Video (apagada al copiarla, como hace el juego con las que no se ven)
            bool estaba = v.headerRoot.activeSelf;
            v.headerRoot.SetActive(false);
            var raiz = UnityEngine.Object.Instantiate(v.headerRoot, v.headerRoot.transform.parent);
            v.headerRoot.SetActive(estaba);
            raiz.name = "SABO.GG";
            RoR2.UI.CarouselController plantilla = null;
            foreach (var cc in raiz.GetComponentsInChildren<RoR2.UI.CarouselController>(true))
                if (cc.settingName == "hud_scale") plantilla = cc;
            if (plantilla == null) { UnityEngine.Object.Destroy(raiz); return; }
            var padre = plantilla.transform.parent;
            // fuera todo lo del juego de la copia (resolucion, pantalla completa, gamma...): solo quedan los nuestros
            foreach (var c in raiz.GetComponentsInChildren<RoR2.UI.BaseSettingsControl>(true))
                if (c != plantilla) UnityEngine.Object.DestroyImmediate(c.gameObject);
            var fovs = new List<string>();
            for (int g = 60; g <= 170; g += 10) fovs.Add(g.ToString(CultureInfo.InvariantCulture));
            int n = 0;
            Copiar(plantilla, padre, "SABO_RECOMENDADO", "sabo_recomendado", new[] { "propios", "amor" }, "SABO_R_", n++);
            Copiar(plantilla, padre, "SABO_FOV", "sabo_fov", fovs.ToArray(), "SABO_G_", n++);
            Copiar(plantilla, padre, "SABO_FOVFIJO", "sabo_fov_fijo", new[] { "1", "0" }, "SABO_B_", n++);
            Copiar(plantilla, padre, "SABO_CORRER", "sabo_correr", new[] { "1", "0" }, "SABO_B_", n++);
            // la del juego (oculta en sus menus): el raton va mas lento mientras corres
            Copiar(plantilla, padre, "SABO_SENS", "enable_sprint_sensitivity_slowdown", new[] { "1", "0" }, "SABO_B_", n++);
            Copiar(plantilla, padre, "SABO_CONTORNO", "sabo_contorno", new[] { "amarillo", "blanco", "cian" }, "SABO_C_", n++);
            Copiar(plantilla, padre, "SABO_AUDIO", "sabo_audio", new[] { "1", "0" }, "SABO_B_", n++);
            UnityEngine.Object.DestroyImmediate(plantilla.gameObject);
            // el boton de arriba: copia del de Video, con su texto
            var boton = UnityEngine.Object.Instantiate(v.headerButton.gameObject, v.headerButton.transform.parent);
            boton.name = "SABO.GG";
            boton.transform.SetAsLastSibling();
            foreach (var t in boton.GetComponentsInChildren<RoR2.UI.LanguageTextMeshController>(true)) t.token = "SABO_TAB";
            var h = v;
            h.headerName = "SABO";
            h.headerButton = boton.GetComponent<RoR2.UI.HGButton>();
            h.tmpHeaderText = boton.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            h.headerRoot = raiz;
            if (h.tmpHeaderText != null) h.tmpHeaderText.text = "SABO.GG";
            nav.headers.Add(h);
            var reh = typeof(RoR2.UI.HGHeaderNavigationController).GetMethod("RebuildHeaders",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (reh != null) reh.Invoke(nav, null);
            Logger.LogInfo("SABO: pestana SABO.GG puesta (" + nav.headers.Count + " pestanas)");
        }

        static void Copiar(RoR2.UI.CarouselController cc, Transform padre, string nombre, string convar, string[] valores,
                           string prefijo, int sitio)
        {
            var go = cc.gameObject;
            go.SetActive(false);
            var copia = UnityEngine.Object.Instantiate(go, padre);
            go.SetActive(true);
            copia.name = nombre;
            copia.transform.SetSiblingIndex(sitio);
            var c = copia.GetComponent<RoR2.UI.CarouselController>();
            c.settingName = convar;
            c.nameToken = nombre;
            var lista = new RoR2.UI.CarouselController.Choice[valores.Length];
            for (int i = 0; i < valores.Length; i++)
                lista[i] = new RoR2.UI.CarouselController.Choice { suboptionDisplayToken = prefijo + valores[i], convarValue = valores[i] };
            c.choices = lista;
            foreach (var t in copia.GetComponentsInChildren<RoR2.UI.LanguageTextMeshController>(true))
                if (!string.IsNullOrEmpty(t.token) && t.token == cc.nameToken) t.token = nombre;
            copia.SetActive(true);
        }

        // los ajustes recomendados (los que usa Amor el 27-oct): FOV 120 fijo al correr, correr siempre, sin bajar la
        // sensibilidad al correr, contorno amarillo y sonido para cascos
        bool SonLosDeAmor()
        {
            var sens = RoR2.Console.instance != null ? RoR2.Console.instance.FindConVar("enable_sprint_sensitivity_slowdown") : null;
            return Mathf.Abs(fov - 120f) < 0.5f && fovFijo && correr && color == "amarillo" && audioCascos
                && (sens == null || sens.GetString() == "0");
        }

        void PonerLosDeAmor()
        {
            if (SonLosDeAmor()) return;
            fov = 120f; fovFijo = true; correr = true; color = "amarillo"; audioCascos = true; audioPuesto = null; resaltar = true;
            var sens = RoR2.Console.instance != null ? RoR2.Console.instance.FindConVar("enable_sprint_sensitivity_slowdown") : null;
            if (sens != null) sens.SetString("0");
            GuardarOpciones();
            Logger.LogInfo("SABO: puestos los ajustes recomendados");
        }

        internal float Fov { get { return fov; } }

        internal void PonerFov(float v)
        {
            v = Mathf.Clamp(Mathf.Round(v), 60f, 170f);
            if (Mathf.Abs(v - fov) < 0.5f) return;
            fov = v;
            GuardarOpciones();
        }

        static void Poner(List<string> l, string clave, string valor, string comentario)
        {
            for (int i = 0; i < l.Count; i++)
            {
                int j = l[i].IndexOf('=');
                if (j > 0 && !l[i].TrimStart().StartsWith("#") && l[i].Substring(0, j).Trim().ToLowerInvariant() == clave)
                { l[i] = clave + " = " + valor; return; }
            }
            if (comentario != null) l.Add(comentario);
            l.Add(clave + " = " + valor);
        }

        void GuardarOpciones()
        {
            string ruta = RutaCfg();
            try
            {
                var l = new List<string>(File.Exists(ruta) ? File.ReadAllLines(ruta) : new string[0]);
                Poner(l, "fov", fov.ToString("0", CultureInfo.InvariantCulture), null);
                Poner(l, "color", color, "# color: del contorno, amarillo (el del juego), blanco o cian (el de SABO)");
                Poner(l, "correr_siempre", correr ? "si" : "no", "# correr_siempre: sprint automatico mientras andas hacia delante (si / no)");
                Poner(l, "fov_fijo", fovFijo ? "si" : "no", "# fov_fijo: el FOV no se abre al correr (si / no)");
                Poner(l, "audio_cascos", audioCascos ? "si" : "no", "# audio_cascos: el sonido en modo cascos (si / no)");
                Poner(l, "resaltar", resaltar ? "si" : "no", null);
                File.WriteAllText(ruta, string.Join("\r\n", l.ToArray()) + "\r\n", new UTF8Encoding(false));
                cfgHora = File.GetLastWriteTimeUtc(ruta);
            }
            catch (Exception e) { Logger.LogWarning("SABO: guardar opciones: " + e.Message); }
        }

        // ------------------------------------------------------------ lo que se ve

        // (27-oct noche, Amor) el contorno solo mientras se pueda usar: se pregunta al propio objeto (IInteractable,
        // lo mismo que mira el juego para el boton de usar) desde el Interactor del jugador. Disabled = ya no
        // (cofre abierto, baliza usada, santuario agotado); ConditionsNotMet (sin dinero) y Available = si (impresora,
        // altar de ofrendas o santuario con usos). Sin IInteractable, la PurchaseInteraction; sin nada, encendido.
        // Cada cambio de estado se apunta en el log (una vez por objeto y estado, tope 300) para no adivinar.
        readonly Dictionary<int, string> estadoVisto = new Dictionary<int, string>();
        int apuntados;

        void Resaltar()
        {
#if SABO
            // (28-oct, Amor: «en este modo, que no se marque todo, porque esta todo centrado») en la SABO.GG RUN no hay nada
            // que buscar: se apagan una vez los contornos puestos y se deja al juego (el suyo, al mirar algo, sigue)
            if (arenaActiva && Run.instance != null)
            {
                if (!contornosApagados)
                {
                    foreach (var h in Highlight.readonlyHighlightList) if (h != null && h.isOn) h.isOn = false;
                    contornosApagados = true;
                }
                return;
            }
            contornosApagados = false;
#endif
            var yo = Yo();
            var cuerpo = yo != null ? yo.GetBody() : null;
            var inter = cuerpo != null ? cuerpo.GetComponent<Interactor>() : null;
            foreach (var h in Highlight.readonlyHighlightList)
            {
                if (h == null) continue;
                string como;
                bool usable;
                var ii = h.GetComponentInParent<IInteractable>();
                var pi = h.GetComponentInParent<PurchaseInteraction>();
                if (ii != null && inter != null)
                {
                    var a = ii.GetInteractability(inter);
                    usable = a != Interactability.Disabled;
                    como = ii.GetType().Name + "=" + a;
                }
                else if (pi != null) { usable = pi.available; como = "PurchaseInteraction.available=" + pi.available; }
                else { usable = true; como = "sin IInteractable"; }
                int id = h.GetInstanceID();
                string e = usable + "|" + como;
                string antes;
                if (apuntados < 300 && (!estadoVisto.TryGetValue(id, out antes) || antes != e))
                {
                    if (antes != null)
                    {
                        apuntados++;
                        Logger.LogInfo("SABO: contorno " + (usable ? "ON " : "OFF ") + h.gameObject.name + " (" + como + ")");
                    }
                    estadoVisto[id] = e;
                }
                if (h.isOn != usable) h.isOn = usable;
                if (usable)
                {
                    h.highlightColor = Highlight.HighlightColor.custom;
                    h.CustomColor = COLORES[COLORES.ContainsKey(color) ? color : "amarillo"];
                    if (h.strength < 1f) h.strength = 1f;
                }
            }
        }

        // BepInEx\config\gg.sabo.ror2.cfg, a mano: el sistema de opciones de BepInEx necesita
        // Newtonsoft.Json y el juego (1.5.0) ya no la trae (el mod no arrancaba, 27-oct).
        static string RutaCfg() { return System.IO.Path.Combine(Paths.ConfigPath, "gg.sabo.ror2.cfg"); }

        void LeerOpciones()
        {
            string ruta = RutaCfg();
            try
            {
                if (!File.Exists(ruta))
                    File.WriteAllText(ruta, "# SABO para Risk of Rain 2\r\n"
                        + "# fov: campo de vision HORIZONTAL en grados (como Minecraft o Devil Daggers). El juego trae unos 91. 0 = no tocarlo.\r\n"
                        + "fov = 120\r\n"
                        + "# resaltar: cofres, barriles, santuarios, balizas y todo lo que se puede usar, con el contorno siempre puesto.\r\n"
                        + "resaltar = si\r\n"
                        + "# correr_siempre: sprint automatico mientras andas hacia delante (si / no)\r\n"
                        + "correr_siempre = si\r\n"
                        + "# reiniciar_tecla: mantenerla reiniciar_segundos en una run = run nueva (no = apagado)\r\n"
                        + "reiniciar_tecla = LeftControl+R\r\n"
                        + "reiniciar_segundos = 5\r\n"
                        + "# audio_cascos: el sonido en modo cascos (izquierda y derecha mas separadas); no = altavoces\r\n"
                        + "audio_cascos = si\r\n", new UTF8Encoding(false));
                foreach (var linea in File.ReadAllLines(ruta))
                {
                    var l = linea.Trim();
                    if (l.Length == 0 || l[0] == '#') continue;
                    int i = l.IndexOf('=');
                    if (i < 0) continue;
                    string k = l.Substring(0, i).Trim().ToLowerInvariant(), v = l.Substring(i + 1).Trim().ToLowerInvariant();
                    float f;
                    if (k == "fov" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) fov = f;
                    else if (k == "color" && COLORES.ContainsKey(v)) color = v;
                    else if (k == "correr_siempre") correr = v == "si" || v == "sí" || v == "true" || v == "1";
                    else if (k == "reiniciar_tecla") reiniciarTecla = l.Substring(i + 1).Trim();
                    else if (k == "reiniciar_segundos" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) reiniciarSeg = Mathf.Clamp(f, 1f, 30f);
                    else if (k == "atravesar_aliados") atravesarAliados = v == "si" || v == "sí" || v == "true" || v == "1";
                    else if (k == "audio_cascos") { audioCascos = v == "si" || v == "sí" || v == "true" || v == "1"; audioPuesto = null; }
                    else if (k == "fov_fijo") fovFijo = v == "si" || v == "sí" || v == "true" || v == "1";
                    else if (k == "resaltar") resaltar = v == "si" || v == "sí" || v == "true" || v == "1";
                }
            }
            catch (Exception e) { Logger.LogWarning("SABO: opciones: " + e.Message); }
            try { cfgHora = File.GetLastWriteTimeUtc(ruta); } catch { }
            Logger.LogInfo("SABO: fov " + fov + ", resaltar " + resaltar + ", correr_siempre " + (correr ? "on" : "off") + ", fov_fijo " + (fovFijo ? "on" : "off") + ", audio_cascos " + (audioCascos ? "on" : "off") + ", reiniciar " + reiniciarTecla + " " + reiniciarSeg + " s");
        }

        // ------------------------------------------------------------ utiles

        static CharacterMaster Yo()
        {
            var u = LocalUserManager.GetFirstLocalUser();
            return u != null && u.cachedMasterController != null ? u.cachedMasterController.master : null;
        }

        static string Cuerpo(CharacterBody b) { return b != null ? BodyCatalog.GetBodyName(b.bodyIndex) : null; }
        static string Nombre(CharacterBody b) { return b != null ? Language.GetString(b.baseNameToken) : null; }

        void Escribir(string tipo, string resto)
        {
            if (fichero == null) return;
            var sb = new StringBuilder(160);
            sb.Append("{\"t\":").Append((long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds)
              .Append(",\"tipo\":\"").Append(tipo).Append('"');
            if (Run.instance != null) sb.Append(",\"rt\":").Append(N(Run.instance.GetRunStopwatch()));
            if (resto.Length > 0) sb.Append(',').Append(resto);
            sb.Append('}');
            try { fichero.WriteLine(sb.ToString()); } catch { }
        }

        void Seguro(Action a)
        {
            try { a(); } catch (Exception e) { Logger.LogWarning("SABO: " + e.GetType().Name + ": " + e.Message); }
        }

        static string N(float v) { return float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.###", CultureInfo.InvariantCulture); }

        static string Txt(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder(s.Length + 2).Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }

    // una opcion del juego ("sabo_fov", "sabo_contorno"): el control la lee y la escribe como cualquier otra
    class SaboConVar : RoR2.ConVar.BaseConVar
    {
        readonly Func<string> leer;
        readonly Action<string> poner;
        public SaboConVar(string nombre, Func<string> leer, Action<string> poner)
            : base(nombre, RoR2.ConVarFlags.None, leer(), "SABO") { this.leer = leer; this.poner = poner; }
        public override void SetString(string v) { poner(v); }
        public override string GetString() { return leer(); }
    }
}
