// Screen footprints include a gap around each marker and account for the pin's bottom anchor.
const reportPin = { left: 22, right: 22, top: 46, bottom: 6 };
const counter = { left: 23, right: 23, top: 23, bottom: 23 };
const bucketSize = 96;

function footprint(group) {
    return group.pins.length === 1 ? reportPin : counter;
}

function overlaps(first, second) {
    const a = footprint(first);
    const b = footprint(second);
    const dx = second.pixel.x - first.pixel.x;
    const dy = second.pixel.y - first.pixel.y;
    return dx > -a.left - b.right && dx < a.right + b.left &&
        dy > -a.top - b.bottom && dy < a.bottom + b.top;
}

const bucketKey = (x, y) => `${x}:${y}`;

export function clusterProjectedPins(pins, project) {
    const groups = new Set();
    const buckets = new Map();

    function findOverlap(group, x, y) {
        for (let dx = -1; dx <= 1; dx++) {
            for (let dy = -1; dy <= 1; dy++) {
                const nearby = buckets.get(bucketKey(x + dx, y + dy));
                for (const neighbor of nearby ?? []) {
                    if (overlaps(group, neighbor))
                        return neighbor;
                }
            }
        }
        return null;
    }

    for (const pin of pins) {
        let group = { pins: [pin], pixel: project(pin) };
        if (!Number.isFinite(group.pixel.x) || !Number.isFinite(group.pixel.y))
            continue;

        // Recheck after a merge because the new counter moves to the center of its reports.
        while (true) {
            const x = Math.floor(group.pixel.x / bucketSize);
            const y = Math.floor(group.pixel.y / bucketSize);
            const neighbor = findOverlap(group, x, y);
            if (!neighbor) {
                group.bucket = bucketKey(x, y);
                if (!buckets.has(group.bucket)) buckets.set(group.bucket, new Set());
                buckets.get(group.bucket).add(group);
                groups.add(group);
                break;
            }

            const bucket = buckets.get(neighbor.bucket);
            bucket.delete(neighbor);
            if (bucket.size === 0) buckets.delete(neighbor.bucket);
            groups.delete(neighbor);

            const count = group.pins.length;
            const nearbyCount = neighbor.pins.length;
            const pixel = {
                x: (group.pixel.x * count + neighbor.pixel.x * nearbyCount) / (count + nearbyCount),
                y: (group.pixel.y * count + neighbor.pixel.y * nearbyCount) / (count + nearbyCount)
            };
            for (const current of group.pins) neighbor.pins.push(current);
            group = { pins: neighbor.pins, pixel };
        }
    }

    return [...groups];
}
