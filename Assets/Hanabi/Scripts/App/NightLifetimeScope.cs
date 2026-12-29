using System;
using System.Linq;
using Hanabi.Audio;
using Hanabi.Core;
using Hanabi.Rendering;
using Hanabi.UI;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Hanabi.App
{
    public sealed class NightLifetimeScope : LifetimeScope
    {
        public FireworkCatalogAsset catalog;
        public DirectorConfigAsset direction;
        public SoundBank bank;
        public ShowRenderAssets art;
        public ShowRendererFeature feature;
        public NightView view;
        public Camera nightCamera;

        protected override void Configure(IContainerBuilder builder)
        {
            var specs = catalog.Read();
            var options = new LaunchOptions(direction.config, Arguments());
            var store = new JsonSaveStore(Application.persistentDataPath);
            var settings = new ShowSettingsService(store);
            var known = settings.Data.log.entries.Select(entry => entry.id);
            var director = new ShowDirector(direction.config, specs, options.Seed, known);
            builder.RegisterInstance(specs);
            builder.RegisterInstance(options);
            builder.RegisterInstance(direction.config);
            builder.RegisterInstance(director);
            builder.RegisterInstance<ISaveStore>(store);
            builder.Register<ShowSettingsService>(_ => settings, Lifetime.Scoped);
            builder.RegisterInstance(bank);
            builder.RegisterInstance(art);
            builder.RegisterInstance(feature);
            builder.RegisterInstance(nightCamera);
            builder.RegisterInstance<INightUi>(view);
            builder.Register<MuteBootstrap>(Lifetime.Scoped).As<IMutePolicy>();
            builder.Register<ShowAudio>(scope => new ShowAudio(bank, scope.Resolve<IMutePolicy>(),
                transform, options.Seed), Lifetime.Scoped).AsSelf().As<IShowAudio>();
            builder.Register<ShowRenderer>(_ => new ShowRenderer(art), Lifetime.Scoped).AsSelf().As<IShowRenderer>();
            builder.Register<ScriptedShow>(Lifetime.Scoped);
            builder.Register<NightClock>(Lifetime.Scoped);
            builder.Register<FigureDirector>(Lifetime.Scoped);
            builder.Register<AfterglowState>(Lifetime.Scoped);
            builder.Register<NightStage>(Lifetime.Scoped);
            builder.Register<PhotoService>(Lifetime.Scoped);
            builder.RegisterEntryPoint<ShowDriver>(Lifetime.Scoped);
            builder.RegisterEntryPoint<FrameMeter>(Lifetime.Scoped);
            builder.RegisterBuildCallback(scope => feature.Bind(scope.Resolve<ShowRenderer>()));
        }

        static string[] Arguments()
        {
#if UNITY_EDITOR
            // The editor has no launch arguments of its own, so tools hand them over here.
            string given = UnityEditor.SessionState.GetString("Hanabi.Arguments", "");
            if (given.Length > 0)
                return given.Split(' ');
#endif
            return Environment.GetCommandLineArgs();
        }

        protected override void OnDestroy()
        {
            if (feature)
                feature.Bind(null);
            base.OnDestroy();
        }
    }
}
