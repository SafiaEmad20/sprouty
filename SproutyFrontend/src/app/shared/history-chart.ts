import { Component, computed, input } from '@angular/core';
import { SensorReading } from '../models';

export type ChartMetric = 'moisture' | 'temperature' | 'humidity' | 'light';

/** Nice y-axis bounds that include the ideal band and every reading, with a little padding. */
export function chartBounds(values: number[], min: number, max: number): { lo: number; hi: number } {
  const lo = Math.min(min, ...values), hi = Math.max(max, ...values);
  const pad = Math.max(2, (hi - lo) * 0.1);
  return { lo: Math.floor(lo - pad), hi: Math.ceil(hi + pad) };
}

@Component({
  selector: 'app-history-chart',
  template: `
    @if (data().length === 0) {
      <p class="muted chart-note">No readings yet. The history appears after the first reading.</p>
    } @else {
      <div class="chart-wrap">
        <div class="y-axis muted" aria-hidden="true">
          @for (t of ticks(); track t.v) { <span [style.top.%]="t.pct">{{ t.v }}{{ unit() }}</span> }
        </div>
        <svg viewBox="0 0 600 200" preserveAspectRatio="none" role="img"
             [attr.aria-label]="label() + ' history from ' + firstLabel() + ' to ' + lastLabel()">
          @for (t of ticks(); track t.v) { <line x1="0" [attr.y1]="t.pct * 2" x2="600" [attr.y2]="t.pct * 2" class="grid-line"/> }
          <rect x="0" [attr.y]="band().y" width="600" [attr.height]="band().h" class="ideal-band"/>
          @if (data().length > 1) {
            <polyline [attr.points]="points()" fill="none" class="chart-line" stroke-width="3" stroke-linejoin="round" stroke-linecap="round" vector-effect="non-scaling-stroke"/>
          }
        </svg>
        @for (p of dots(); track $index) {
          <span class="dot" [style.left.%]="p.x / 6" [style.top.%]="p.y / 2" [attr.title]="p.title"></span>
        }
      </div>
      <div class="muted axis"><span>{{ firstLabel() }}</span><span class="legend"><i></i> Ideal range</span><span>{{ lastLabel() }}</span></div>
      @if (data().length === 1) { <p class="muted chart-note">Only one reading so far. The line appears from the second reading.</p> }
    }`,
  styles: [`
    .chart-wrap{position:relative;margin-left:44px}
    svg{width:100%;height:210px;display:block;background:var(--surface);border-radius:12px;overflow:visible}
    .grid-line{stroke:var(--line);stroke-dasharray:4 5;vector-effect:non-scaling-stroke}
    .ideal-band{fill:var(--surface-sage);opacity:.85}.chart-line{stroke:var(--forest)}
    .y-axis{position:absolute;left:-44px;top:0;height:210px;width:40px;font-size:10px}
    .y-axis span{position:absolute;right:0;transform:translateY(-50%)}
    .dot{position:absolute;width:10px;height:10px;border-radius:50%;background:var(--forest);border:2px solid var(--surface);transform:translate(-50%,-50%);margin-top:0}
    .axis{display:flex;justify-content:space-between;align-items:center;font-size:10px;margin:8px 0 0 44px}
    .legend{display:flex;align-items:center;gap:6px}.legend i{width:14px;height:8px;border-radius:2px;background:var(--surface-sage);display:inline-block}
    .chart-note{font-size:12px;margin:10px 0 0}
  `],
})
export class HistoryChart {
  data = input.required<SensorReading[]>();
  metric = input.required<ChartMetric>();
  min = input.required<number>();
  max = input.required<number>();
  label = input('Reading');
  unit = input('%');

  firstLabel = computed(() => this.data().length ? this.format(this.data()[0].recordedAt) : '');
  lastLabel = computed(() => this.data().length ? this.format(this.data()[this.data().length - 1].recordedAt) : '');

  private values = computed(() => this.data().map(d => Number(d[this.metric()] ?? 0)));
  private range = computed(() => chartBounds(this.values(), this.min(), this.max()));

  /** y in the 0..200 viewBox (0 = top). */
  private y(v: number) { const { lo, hi } = this.range(); return 200 - ((v - lo) / (hi - lo)) * 200; }
  private x(i: number) { const n = this.data().length; return n <= 1 ? 300 : (i / (n - 1)) * 600; }

  ticks = computed(() => {
    const { lo, hi } = this.range();
    return [hi, Math.round((lo + hi) / 2), lo].map(v => ({ v, pct: this.y(v) / 2 }));
  });
  band = computed(() => ({ y: this.y(this.max()), h: this.y(this.min()) - this.y(this.max()) }));
  points = computed(() => this.values().map((v, i) => `${this.x(i)},${this.y(v)}`).join(' '));

  /** Dots for the last 30 readings (more would clutter the line). */
  dots = computed(() => {
    const vals = this.values(); const start = Math.max(0, vals.length - 30);
    return vals.slice(start).map((v, k) => ({
      x: this.x(start + k), y: this.y(v),
      title: `${v}${this.unit()} · ${this.format(this.data()[start + k].recordedAt)}`,
    }));
  });

  private format(value: string) {
    const d = new Date(value);
    return Number.isNaN(d.getTime()) ? '—' : new Intl.DateTimeFormat('en', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' }).format(d);
  }
}
