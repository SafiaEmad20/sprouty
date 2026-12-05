import { Component, computed, input } from '@angular/core';

export type GaugeIcon = 'moisture' | 'temperature' | 'humidity' | 'light';

/** A reading shown on a track, with the plant's ideal range highlighted. */
@Component({
  selector: 'app-gauge',
  template: `
  <div class="card g" [class]="'card g ' + state()">
    <div class="top">
      <span class="name">
        <span class="ico" aria-hidden="true">
          @switch (icon()) {
            @case ('moisture') { <svg viewBox="0 0 24 24"><path d="M12 3s6 6.6 6 11a6 6 0 0 1-12 0c0-4.4 6-11 6-11Z"/></svg> }
            @case ('temperature') { <svg viewBox="0 0 24 24"><path d="M10 4a2 2 0 1 1 4 0v9.3a4 4 0 1 1-4 0Z"/><path d="M12 9v7"/></svg> }
            @case ('humidity') { <svg viewBox="0 0 24 24"><path d="M7 18a4 4 0 0 1-.6-8A6 6 0 0 1 18 9a4.5 4.5 0 0 1-.5 9Z"/><path d="M9 21l1-2M13 21l1-2"/></svg> }
            @case ('light') { <svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/></svg> }
          }
        </span>
        {{ label() }}
      </span>
      <span class="badge" [class]="'badge ' + state()">{{ stateText() }}</span>
    </div>
    <div class="val">{{ value() }}<small>{{ unit() }}</small></div>
    <div class="track" role="img" [attr.aria-label]="label() + ' ' + value() + unit() + ', ideal ' + min() + ' to ' + max()">
      <div class="ideal" [style.left.%]="pos(min())" [style.width.%]="pos(max()) - pos(min())"></div>
      <div class="marker" [style.left.%]="pos(value())"></div>
    </div>
    <div class="muted range">Ideal {{ min() }}–{{ max() }}{{ unit() }}</div>
  </div>`,
  styles: [`
    .g{padding:1rem} .top{display:flex;justify-content:space-between;align-items:center;gap:8px;font-weight:700}
    .name{display:flex;align-items:center;gap:8px}
    .ico{width:30px;height:30px;border-radius:9px;display:grid;place-items:center;background:var(--surface-soft);color:var(--forest);flex:none}
    .ico svg{width:18px;height:18px;fill:none;stroke:currentColor;stroke-width:2;stroke-linecap:round;stroke-linejoin:round}
    .val{font:700 2.4rem var(--font-head)} small{font-size:1rem;color:var(--muted);margin-left:.15rem}
    .track{position:relative;height:12px;background:var(--surface-soft);border-radius:99px;margin:.4rem 0}
    .ideal{position:absolute;top:0;bottom:0;background:var(--surface-sage);border-radius:99px}
    .marker{position:absolute;top:-4px;width:6px;height:20px;border-radius:3px;background:var(--ink);transform:translateX(-50%);transition:left .6s}
    .range{font-size:.85rem}
  `],
})
export class Gauge {
  label = input.required<string>(); icon = input<GaugeIcon>('moisture'); unit = input('%');
  value = input.required<number>(); min = input.required<number>(); max = input.required<number>();
  scaleMin = input(0); scaleMax = input(100);

  pos(v: number) { const a = this.scaleMin(), b = this.scaleMax(); return Math.max(0, Math.min(100, ((v - a) / (b - a)) * 100)); }
  state = computed(() => {
    const v = this.value(), span = this.max() - this.min();
    if (v < this.min() || v > this.max()) return 'bad';
    return v < this.min() + span * 0.1 || v > this.max() - span * 0.1 ? 'warn' : 'ok';
  });
  stateText = computed(() => ({ ok: 'In range', warn: 'Near limit', bad: this.value() < this.min() ? 'Too low' : 'Too high' }[this.state()]));
}
