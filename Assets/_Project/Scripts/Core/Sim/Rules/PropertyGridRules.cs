using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Pure, engine-free interior grid placement rules: 90-degree rotated footprint, bounds checks,
    /// tile occupancy collision checks, carried furniture stock helpers, and world-to-grid snapping.
    /// </summary>
    public static class PropertyGridRules
    {
        public const float DefaultCellSize = 1.0f;

        public static int NormalizeRotation(int rotationSteps)
        {
            int r = rotationSteps % 4;
            return r < 0 ? r + 4 : r;
        }

        public static void EffectiveFootprint(int width, int depth, int rotationSteps, out int effW, out int effD)
        {
            int w = width < 1 ? 1 : width;
            int d = depth < 1 ? 1 : depth;
            int rot = NormalizeRotation(rotationSteps);
            if (rot == 1 || rot == 3)
            {
                effW = d;
                effD = w;
            }
            else
            {
                effW = w;
                effD = d;
            }
        }

        public static bool InBounds(int gx, int gz, int effW, int effD, int gridW, int gridD)
        {
            if (gridW <= 0 || gridD <= 0 || effW <= 0 || effD <= 0) return false;
            return gx >= 0 && gz >= 0 && gx + effW <= gridW && gz + effD <= gridD;
        }

        public static bool Overlaps(int ax, int az, int aw, int ad, int bx, int bz, int bw, int bd)
        {
            return ax < bx + bw && ax + aw > bx && az < bz + bd && az + ad > bz;
        }

        public static bool CanPlace(
            IList<PlacedFurniture> existing,
            FurnitureItemDef def,
            int gx,
            int gz,
            int rotationSteps,
            int gridW,
            int gridD,
            out string error)
        {
            error = "";
            if (def == null) { error = "unknown furniture item"; return false; }
            int effW, effD;
            EffectiveFootprint(def.FootprintW, def.FootprintD, rotationSteps, out effW, out effD);
            if (!InBounds(gx, gz, effW, effD, gridW, gridD))
            {
                error = "outside room grid";
                return false;
            }
            if (existing != null)
            {
                for (int i = 0; i < existing.Count; i++)
                {
                    PlacedFurniture p = existing[i];
                    if (p == null) continue;
                    FurnitureItemDef pDef = FurnitureCatalog.Find(p.furnitureId);
                    int pw = pDef != null ? pDef.FootprintW : 1;
                    int pd = pDef != null ? pDef.FootprintD : 1;
                    int peW, peD;
                    EffectiveFootprint(pw, pd, p.rotationSteps, out peW, out peD);
                    if (Overlaps(gx, gz, effW, effD, p.gridX, p.gridZ, peW, peD))
                    {
                        error = "tile occupied";
                        return false;
                    }
                }
            }
            return true;
        }

        public static void WorldToGrid(float worldX, float worldZ, float originX, float originZ, float cellSize, out int gx, out int gz)
        {
            float cs = cellSize > 0.01f ? cellSize : DefaultCellSize;
            gx = (int)Math.Floor((worldX - originX) / cs);
            gz = (int)Math.Floor((worldZ - originZ) / cs);
        }

        public static void GridToWorldCenter(int gx, int gz, int effW, int effD, float originX, float originZ, float cellSize, out float wx, out float wz)
        {
            float cs = cellSize > 0.01f ? cellSize : DefaultCellSize;
            wx = originX + (gx + effW * 0.5f) * cs;
            wz = originZ + (gz + effD * 0.5f) * cs;
        }

        // ---- carried stock helpers

        public static int CountOf(IList<FurnitureStock> list, string furnitureId)
        {
            if (list == null || string.IsNullOrEmpty(furnitureId)) return 0;
            int total = 0;
            for (int i = 0; i < list.Count; i++)
            {
                FurnitureStock s = list[i];
                if (s != null && s.count > 0 && string.Equals(s.furnitureId, furnitureId, StringComparison.Ordinal))
                    total += s.count;
            }
            return total;
        }

        public static int Total(IList<FurnitureStock> list)
        {
            if (list == null) return 0;
            int total = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].count > 0) total += list[i].count;
            }
            return total;
        }

        public static void AddStock(List<FurnitureStock> list, string furnitureId, int count)
        {
            if (list == null || string.IsNullOrEmpty(furnitureId) || count <= 0) return;
            for (int i = 0; i < list.Count; i++)
            {
                FurnitureStock s = list[i];
                if (s != null && string.Equals(s.furnitureId, furnitureId, StringComparison.Ordinal))
                {
                    s.count += count;
                    return;
                }
            }
            list.Add(new FurnitureStock(furnitureId, count));
        }

        public static bool TryConsumeStock(List<FurnitureStock> list, string furnitureId, int count)
        {
            if (list == null || string.IsNullOrEmpty(furnitureId) || count <= 0) return false;
            for (int i = 0; i < list.Count; i++)
            {
                FurnitureStock s = list[i];
                if (s != null && string.Equals(s.furnitureId, furnitureId, StringComparison.Ordinal) && s.count >= count)
                {
                    s.count -= count;
                    if (s.count <= 0) list.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }
    }
}
