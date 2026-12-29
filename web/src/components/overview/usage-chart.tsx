"use client";

import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { formatCost, formatCount } from "@/lib/format";
import { type DayRow } from "@/lib/metrics";

// Distinguishable in light and dark mode, and for the common kinds of color blindness.
const COLORS = [
  "#2563eb",
  "#f59e0b",
  "#10b981",
  "#8b5cf6",
  "#ef4444",
  "#06b6d4",
  "#84cc16",
  "#ec4899",
];

/** Stacked bars: one bar per day, one segment per model. */
export function UsageChart({
  rows,
  models,
  metric,
  colorOrder = models,
}: {
  rows: DayRow[];
  models: string[];
  metric: "cost" | "calls";
  /** Models in a fixed order, so a model keeps its color in every chart. */
  colorOrder?: string[];
}) {
  const format = (value: number) =>
    metric === "cost" ? (value === 0 ? "$0" : formatCost(value)) : formatCount(value);

  const colorIndex = (model: string) => Math.max(0, colorOrder.indexOf(model));

  return (
    <div className="h-64 w-full">
      <ResponsiveContainer width="100%" height="100%">
        <BarChart data={rows} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
          <CartesianGrid strokeDasharray="3 3" vertical={false} opacity={0.3} />
          <XAxis dataKey="day" tickFormatter={(day: string) => day.slice(5)} fontSize={12} />
          <YAxis
            fontSize={12}
            width={56}
            allowDecimals={metric === "cost"}
            tickFormatter={(value: number) => format(value)}
          />
          <Tooltip formatter={(value) => format(Number(value))} />
          <Legend />
          {models.map((model) => (
            <Bar
              key={model}
              dataKey={model}
              stackId="usage"
              fill={COLORS[colorIndex(model) % COLORS.length]}
              isAnimationActive={false}
            />
          ))}
        </BarChart>
      </ResponsiveContainer>
    </div>
  );
}
