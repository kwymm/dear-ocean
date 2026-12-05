using System;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DearOcean
{
    // Tank decorating (PRD §10.3). Works on a TankEditSession copy; nothing is saved until Save().
    public sealed class TankEditor : MonoBehaviour
    {
        public TankEditSession Session { get; private set; }
        public TankView View { get; private set; }
        public string SelectedId { get; private set; }
        public event Action<string> Message;
        public event Action Changed;

        Game game;
        AquariumWorld world;
        Transform marker;
        bool dragging, dragValid = true;
        Vector3 dragStart, grabOffset;
        Plane dragPlane;

        Tank TankData => game.FindTank(Session.tankId);
        Placement Selected => SelectedId == null ? null : Session.placements.Find(p => p.itemId == SelectedId);
        public int Count => Session?.placements.Count ?? 0;

        public void Init(Game game, AquariumWorld world)
        {
            this.game = game;
            this.world = world;
            marker = Shapes.P(transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one, Color.white, glass: true);
            marker.gameObject.SetActive(false);
        }

        public void Begin(TankView view)
        {
            View = view;
            Session = new TankEditSession(game.FindTank(view.tankId));
            SelectedId = null;
            Rebuild();
        }

        public void End()
        {
            if (View) View.ShowSaved(game);
            Session = null;
            View = null;
            SelectedId = null;
            dragging = false;
            marker.gameObject.SetActive(false);
            Changed?.Invoke();
        }

        public bool Contains(string itemId) => Session != null && Session.placements.Any(p => p.itemId == itemId);

        // picked from the panel's list of the tank's items (small ones are hard to tap in the water)
        public void Select(string itemId)
        {
            if (!Contains(itemId)) return;
            SelectedId = itemId;
            Changed?.Invoke();
        }

        void Rebuild()
        {
            View.Show(Session.placements, Session.themeId, true, game);
            UpdateMarker();
            Changed?.Invoke();
        }

        // Drops an item at a free random spot. Returns a message when it cannot.
        public string Add(ItemInstance item)
        {
            if (Contains(item.id)) return null;
            var tank = TankData;
            if (Session.placements.Count >= tank.capacity) return $"수조가 가득 찼어요. (최대 {tank.capacity}개)";
            var t = game.Catalog.Get(item.templateId);
            if (TankSpecs.SizeRank(tank.sizeId) < t.minTank) return "더 큰 수조가 필요해요.";
            var p = new Placement { itemId = item.id, scale = 1f, rotationEuler = new Vector3(0, t.IsSwimmer ? Random.Range(0, 8) * 45f : 180f + Random.Range(-1, 2) * 30f, 0) };
            float r = Game.Radius(t, item, p);
            var inner = View.inner;
            Session.placements.Add(p);
            for (int i = 0; i < 60; i++)
            {
                p.position = new Vector3(
                    Random.Range(-1f, 1f) * (inner.x / 2 - r),
                    t.IsSwimmer ? Random.Range(r, inner.y - r) : 0,
                    Random.Range(-1f, 1f) * (inner.z / 2 - r));
                if (game.CheckPlacement(tank, Session.placements, p) != null) continue;
                SelectedId = item.id;
                Rebuild();
                return null;
            }
            Session.placements.Remove(p);
            return "놓을 자리가 부족해요. 다른 장식을 옮겨 보세요.";
        }

        public void Rotate()
        {
            var p = Selected;
            if (p == null) { Message?.Invoke("먼저 아이템을 눌러 골라 주세요."); return; }
            p.rotationEuler.y = (p.rotationEuler.y + 45f) % 360f;
            View.visuals[p.itemId].transform.localEulerAngles = p.rotationEuler;
        }

        public void CycleScale()
        {
            var p = Selected;
            if (p == null) { Message?.Invoke("먼저 아이템을 눌러 골라 주세요."); return; }
            float old = p.scale;
            p.scale = old > 1.1f ? Game.MinPlacementScale : Mathf.Round((old + 0.2f) * 10f) / 10f;
            var error = game.CheckPlacement(TankData, Session.placements, p);
            if (error != null)
            {
                p.scale = old;
                Message?.Invoke(error);
                return;
            }
            Rebuild();
        }

        public void Recall()
        {
            var p = Selected;
            if (p == null) { Message?.Invoke("먼저 아이템을 눌러 골라 주세요."); return; }
            Session.placements.Remove(p);
            SelectedId = null;
            Rebuild();
        }

        public void NextTheme()
        {
            int i = Array.FindIndex(Themes.All, x => x.id == Session.themeId);
            Session.themeId = Themes.All[(i + 1) % Themes.All.Length].id;
            View.ApplyTheme(Session.themeId);
            Changed?.Invoke();
        }

        public void NextStyle()
        {
            int i = Array.FindIndex(TankStyles.All, x => x.id == Session.styleId);
            Session.styleId = TankStyles.All[(i + 1) % TankStyles.All.Length].id;
            View.ApplyStyle(Session.styleId);
            Changed?.Invoke();
        }

        public string Save() => game.CommitTank(Session);

        public string SelectedName => Selected == null ? null : game.FindItem(SelectedId)?.name;

        void Update()
        {
            if (Session == null || world.InputLocked)
            {
                dragging = false;
                return;
            }
            var cam = world.Cam;
            if (Input.GetMouseButtonDown(0) && !UIKit.PointerOverUI())
            {
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out var hit, 100f, 1 << ItemVisuals.ItemLayer)
                    && hit.collider.TryGetComponent(out ItemTag tag) && View.visuals.ContainsKey(tag.itemId))
                {
                    SelectedId = tag.itemId;
                    var p = Selected;
                    dragStart = p.position;
                    dragging = true;
                    var worldPos = View.items.TransformPoint(p.position);
                    dragPlane = IsSwimmer(p) ? new Plane(-cam.transform.forward, worldPos) : new Plane(View.items.up, View.items.position);
                    grabOffset = dragPlane.Raycast(ray, out var e) ? worldPos - ray.GetPoint(e) : Vector3.zero;
                    Changed?.Invoke();
                }
                else if (SelectedId != null)
                {
                    SelectedId = null;
                    Changed?.Invoke();
                }
            }
            if (dragging && Input.GetMouseButton(0))
            {
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                if (dragPlane.Raycast(ray, out var e))
                {
                    var p = Selected;
                    p.position = ClampInside(p, View.items.InverseTransformPoint(ray.GetPoint(e) + grabOffset));
                    View.visuals[p.itemId].transform.localPosition = p.position;
                    dragValid = game.CheckPlacement(TankData, Session.placements, p) == null;
                }
            }
            if (dragging && Input.GetMouseButtonUp(0))
            {
                dragging = false;
                var p = Selected;
                var error = game.CheckPlacement(TankData, Session.placements, p);
                if (error != null)
                {
                    // invalid drop: snap back to where the drag started (PRD §10.3)
                    p.position = dragStart;
                    View.visuals[p.itemId].transform.localPosition = dragStart;
                    Message?.Invoke(error);
                }
                dragValid = true;
            }
            UpdateMarker();
        }

        bool IsSwimmer(Placement p) => game.Catalog.Get(game.FindItem(p.itemId).templateId).IsSwimmer;

        Vector3 ClampInside(Placement p, Vector3 local)
        {
            var item = game.FindItem(p.itemId);
            var t = game.Catalog.Get(item.templateId);
            float r = Game.Radius(t, item, p);
            var half = View.inner / 2;
            return new Vector3(
                Mathf.Clamp(local.x, -half.x + r, half.x - r),
                t.IsSwimmer ? Mathf.Clamp(local.y, r, View.inner.y - r) : 0,
                Mathf.Clamp(local.z, -half.z + r, half.z - r));
        }

        // A soft bubble around the selection: mint when the spot is fine, pink while it overlaps something.
        void UpdateMarker()
        {
            var show = Session != null && SelectedId != null && View.visuals.ContainsKey(SelectedId);
            marker.gameObject.SetActive(show);
            if (!show) return;
            var bounds = View.visuals[SelectedId].GetComponent<Collider>().bounds;
            marker.position = bounds.center;
            marker.localScale = Vector3.one * bounds.size.x * 1.15f;
            marker.GetComponent<Renderer>().sharedMaterial = Mats.Glass(dragValid ? new Color(0.6f, 0.92f, 0.75f, 0.3f) : new Color(0.96f, 0.55f, 0.55f, 0.4f));
        }
    }
}
