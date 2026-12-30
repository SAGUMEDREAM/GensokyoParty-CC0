// SPDX-License-Identifier: CC0-1.0
using System;
using System.Linq;
using UnityEngine;
#if GP_QUICK36 || UNITY_EDITOR
using GensokyoParty.Quick36;
#endif

namespace GP.Play01
{
    public sealed partial class Play01Game
    {
        public Play01Art ArtCatalog => art;

#if GP_QUICK36 || UNITY_EDITOR
        private void Start()
        {
            if (!paperV11) return;
            var switcher = MakeButton(menu.transform.Find("Surface"), "Quick36", "展会巡游 · 36 格",
                920, 730, 368, 62, OpenQuick36);
            SetButtonSkin(switcher, false);
#if GP_QUICK36
            if (!Environment.GetCommandLineArgs().Contains("-gp-play01-smoke")) OpenQuick36();
#endif
        }

        private void OpenQuick36()
        {
            var classicDistricts = gameObject.scene.GetRootGameObjects()
                .Where(obj => obj.name == "Paper Craft District" && obj.activeSelf).ToArray();
            foreach (var district in classicDistricts) district.SetActive(false);
            var host = new GameObject("THO Quick Party");
            gameObject.SetActive(false);
            var exhibition = host.AddComponent<Quick36Game>();
            exhibition.Art = art;
            Quick36Game.OnExit = () =>
            {
                Quick36Game.OnExit = null;
                host.SetActive(false);
                Destroy(host);
                foreach (var district in classicDistricts) district.SetActive(true);
                gameObject.SetActive(true);
                Resize();
            };
        }
#endif
    }
}
