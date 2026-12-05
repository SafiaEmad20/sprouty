import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, forkJoin, of, switchMap, timer } from 'rxjs';
import { PlantsService } from '../services/plants.service';
import { LatestReading, Plant, PlantType, SensorReading } from '../models';
import { apiErrorMessage } from '../core/api-error';
import { plantPhoto } from '../core/plant-images';
import { Gauge } from '../shared/gauge';
import { ChartMetric, HistoryChart } from '../shared/history-chart';

@Component({ selector: 'app-dashboard', imports: [Gauge, HistoryChart, RouterLink, DatePipe], template: `
  <div class="container dashboard-page"><a routerLink="/my-plants" class="back-link">← My plants</a>
    @if(notFound()){<div class="card"><h2>We couldn't find this plant.</h2><a routerLink="/my-plants">Back to My Plants</a></div>}
    @if(plant(); as p){
      <div class="plant-hero card">
        <div class="plant-hero-image"><img [src]="p.imageUrl || plantPhoto(type())" [alt]="p.nickname"></div>
        <div class="plant-hero-copy"><p class="eyebrow">YOUR GREEN FAMILY</p><h1>{{p.nickname}}</h1><p class="muted">{{type()?.nameEn}} · Added {{p.addedAt | date:'mediumDate'}}</p>
          @if(latest();as l){<span class="status-pill" [class.healthy]="l.status.statusType==='Healthy'" [class.attention]="l.status.statusType!=='Healthy' && l.status.statusType!=='NoData'">{{statusLabel(l.status.statusType)}}</span><p class="plant-voice">“{{l.status.message}}”</p>}
        </div>
        <div class="plant-actions"><a class="btn-outline" [routerLink]="['/edit-plant',p.id]">Edit plant</a><a class="btn-primary" [routerLink]="['/readings',p.id]">＋ Add reading</a><button class="btn-outline" (click)="deletePlant()">Delete</button></div>
      </div>
    }
    @if(latest();as l){@if(l.reading && l.requirement){
      <div class="metric-grid">
        <app-gauge label="Soil moisture" icon="moisture" [value]="l.reading.moisture" [min]="l.requirement.minMoisture" [max]="l.requirement.maxMoisture"/>
        <app-gauge label="Temperature" icon="temperature" unit="°C" [value]="l.reading.temperature" [min]="l.requirement.minTemperature" [max]="l.requirement.maxTemperature" [scaleMin]="0" [scaleMax]="50"/>
        <app-gauge label="Air humidity" icon="humidity" [value]="l.reading.humidity" [min]="l.requirement.minHumidity" [max]="l.requirement.maxHumidity"/>
        <app-gauge label="Light level" icon="light" [value]="l.reading.light" [min]="l.requirement.minLight" [max]="l.requirement.maxLight"/>
      </div>
      <div class="card chart-card"><div class="section-heading"><div><p class="eyebrow">GROWTH OVER TIME</p><h2>Your plant's history</h2></div><div class="tabs">@for(m of metrics;track m.key){<button [class.selected]="metric()===m.key" (click)="metric.set(m.key)">{{m.label}}</button>}</div></div>
        <app-history-chart [data]="history()" [metric]="metric()" [label]="metric()" [unit]="metric()==='temperature' ? '°C' : '%'" [min]="range(l).min" [max]="range(l).max"/>
        <p class="muted updated-note">Updates automatically every 15 seconds@if(l.reading){ · last reading {{l.reading.recordedAt | date:'MMM d, h:mm:ss a'}}}</p>
      </div>
    } @else {<div class="card no-data"><div class="empty-photo"><img [src]="plantPhoto(type())" alt=""></div><h2>I'm waiting for my first reading.</h2><p class="muted">Once your sensor sends its first update, your plant's health will appear here.</p><a class="btn-primary" [routerLink]="['/readings',plant()?.id]">Add a manual reading</a></div>}}
    @if(plant(); as p){
      <section class="card device-card" aria-labelledby="device-title">
        <div><p class="eyebrow">SENSOR SETUP</p><h2 id="device-title">Device connection</h2>
          <p class="muted">Put these two values in the ESP32 so its readings reach <b>{{p.nickname}}</b>. The device sends the code in the <code>X-Device-Code</code> header.</p></div>
        <div class="device-fields">
          <div class="device-field"><span>Sensor ID</span><code>{{p.sensorId || 'Not available'}}</code>@if(p.sensorId){<button type="button" class="btn-outline copy-btn" (click)="copy('sensor', p.sensorId)">{{copied()==='sensor' ? 'Copied ✓' : 'Copy'}}</button>}</div>
          <div class="device-field"><span>Device code</span><code>{{p.deviceCode ? (showCode() ? p.deviceCode : mask(p.deviceCode)) : 'Not available'}}</code>@if(p.deviceCode){<button type="button" class="btn-outline copy-btn" (click)="showCode.set(!showCode())">{{showCode() ? 'Hide' : 'Show'}}</button><button type="button" class="btn-outline copy-btn" (click)="copy('code', p.deviceCode)">{{copied()==='code' ? 'Copied ✓' : 'Copy'}}</button>}</div>
        </div>
        @if(lastSeen(); as seen){<p class="muted device-seen">Last reading received {{seen | date:'MMM d, h:mm a'}}</p>}
      </section>
    }
    @if(error()){<p class="error">{{error()}}</p>}
  </div>`,
})
export class Dashboard {
  private svc = inject(PlantsService); private id = inject(ActivatedRoute).snapshot.params['id']; private destroyRef = inject(DestroyRef); private router = inject(Router);
  plantPhoto = plantPhoto;
  notFound = signal(false); error = signal(''); plant = signal<Plant|null>(null); type = signal<PlantType|null>(null); latest = signal<LatestReading|null>(null); history = signal<SensorReading[]>([]); metric = signal<ChartMetric>('moisture');
  copied = signal<'' | 'sensor' | 'code'>(''); showCode = signal(false); lastSeen = signal<string | null>(null);
  metrics: {key:ChartMetric;label:string}[] = [{key:'moisture',label:'Moisture'},{key:'temperature',label:'Temperature'},{key:'humidity',label:'Humidity'},{key:'light',label:'Light'}];
  constructor(){
    this.svc.getPlant(this.id).subscribe({next:p=>{this.plant.set(p);this.svc.getPlantType(p.plantTypeId).subscribe({next:r=>this.type.set(r.type),error:e=>this.error.set(apiErrorMessage(e))});},error:()=>this.notFound.set(true)});
    // Latest values AND the history chart refresh together, so a new device reading shows up everywhere.
    timer(0,15000).pipe(
      switchMap(()=>forkJoin({
        latest: this.svc.getLatest(this.id).pipe(catchError(e=>{this.error.set(apiErrorMessage(e,'Live readings are temporarily unavailable.'));return of(null);})),
        history: this.svc.getReadings(this.id).pipe(catchError(()=>of(null))),
      })),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(({latest,history})=>{
      if(latest){this.latest.set(latest);this.error.set('');this.lastSeen.set(latest.reading?.recordedAt ?? null);}
      if(history)this.history.set(history);
    });
  }
  statusLabel(s:string){return s==='Healthy'?'Looking good':s==='NoData'?'Waiting for data':'Needs a little love';}
  mask(code:string){return code.length>8 ? code.slice(0,8)+'•'.repeat(10) : '••••••';}
  copy(which:'sensor'|'code', value:string){navigator.clipboard?.writeText(value).then(()=>{this.copied.set(which);setTimeout(()=>this.copied.set(''),1800);},()=>this.error.set('Could not copy. Select the text and copy it manually.'));}
  deletePlant(){const p=this.plant();if(!p||!confirm(`Delete ${p.nickname} and its history?`))return;this.svc.deletePlant(p.id).subscribe({next:()=>this.router.navigate(['/my-plants']),error:e=>this.error.set(apiErrorMessage(e,'Could not delete this plant.'))});}
  range(l:LatestReading){const q=l.requirement!;const m=this.metric();const cap=m[0].toUpperCase()+m.slice(1);return {min:q[('min'+cap) as keyof typeof q] as number,max:q[('max'+cap) as keyof typeof q] as number};}
}
