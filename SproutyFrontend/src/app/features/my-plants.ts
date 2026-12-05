import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';

import { PlantsService } from '../services/plants.service';
import { apiErrorMessage } from '../core/api-error';
import { Plant, PlantStatus, PlantType } from '../models';
import { plantPhoto } from '../core/plant-images';

interface Row {
  plant: Plant;
  type?: PlantType;
  status?: PlantStatus;
}

@Component({
  selector: 'app-my-plants',
  imports: [RouterLink],
  template: `
    <div class="container my-plants-page">

      <div class="section-heading">
        <div>
          <p class="eyebrow">ALL THE LITTLE THINGS YOU GROW</p>
          <h1>Your green family.</h1>
          <p class="muted">
            Every plant has its own little personality. Here's yours.
          </p>
        </div>

        <a class="btn-primary" routerLink="/add-plant">
          ＋ Add a plant
        </a>
      </div>

      @if (query() && rows().length) {
        <p class="muted search-summary">
          {{ rows().length }} {{ rows().length === 1 ? 'plant' : 'plants' }} found for “{{ query() }}” ·
          <a routerLink="/my-plants">Show all</a>
        </p>
      }

      <div class="garden-grid">

        @for (r of rows(); track r.plant.id) {

          <article class="card garden-card">

            <a
              [routerLink]="['/dashboard', r.plant.id]"
              class="garden-image">

              <img
                [src]="r.plant.imageUrl || plantPhoto(r.type)"
                [alt]="r.plant.nickname">

            </a>

            <div class="garden-card-body">

              <div class="garden-card-title">
                <div>
                  <h3>{{ r.plant.nickname }}</h3>
                  <small>{{ r.type?.nameEn }}</small>
                </div>

                <span
                  class="status-pill"
                  [class.healthy]="r.status?.statusType === 'Healthy'"
                  [class.attention]="
                    r.status &&
                    !['Healthy', 'NoData'].includes(r.status.statusType)
                  ">

                  {{ label(r.status) }}

                </span>
              </div>

              <p class="plant-voice">
                {{ r.status?.message || 'Waiting for the first reading.' }}
              </p>

              <div class="garden-card-actions">

                <a [routerLink]="['/dashboard', r.plant.id]">
                  View details
                </a>

                <a [routerLink]="['/edit-plant', r.plant.id]">
                  Edit
                </a>

                <button (click)="remove(r.plant)">
                  Remove
                </button>

                <button
                  class="connect-device-btn"
                  [disabled]="connectingPlantId() === r.plant.id"
                  (click)="connectDevice(r.plant)">

                  {{
                    connectingPlantId() === r.plant.id
                      ? 'Connecting...'
                      : 'Connect Device'
                  }}

                </button>

              </div>

              @if (connectionResult()?.plantId === r.plant.id) {

                <p
                  [class.success-message]="connectionResult()!.success"
                  [class.error-message]="!connectionResult()!.success">

                  {{ connectionResult()!.message }}

                </p>

              }

            </div>

          </article>

        }

      </div>

      @if (loading()) {
        <p class="muted">Loading your plants…</p>
      }

      @if (error()) {
        <p class="error">{{ error() }}</p>
      }

      @if (!loading() && !rows().length && !error() && query()) {
        <div class="card no-data search-empty">
          <h2>No plants match “{{ query() }}”.</h2>
          <p class="muted">Try another name or plant type. Small typos are fine.</p>
          <a class="btn-outline" routerLink="/my-plants">Show all my plants</a>
        </div>
      }

      @if (!loading() && !rows().length && !error() && !query()) {

        <div class="card no-data">

          <div class="empty-photo">
            <img
              src="/images/site/hero.jpg"
              alt="Sunlit green houseplants">
          </div>

          <h2>Your garden is waiting.</h2>

          <p class="muted">
            Choose your first plant and let Sprouty help you care for it.
          </p>

          <a class="btn-primary" routerLink="/add-plant">
            Choose my first plant
          </a>

        </div>

      }

    </div>
  `
})
export class MyPlants {

  plantPhoto = plantPhoto;

  private svc = inject(PlantsService);
  private route = inject(ActivatedRoute);

  rows = signal<Row[]>([]);
  loading = signal(true);
  error = signal('');
  query = signal('');

  connectingPlantId = signal<string | null>(null);

  connectionResult = signal<{
    plantId: string;
    success: boolean;
    message: string;
  } | null>(null);

  constructor() {
    this.route.queryParamMap.subscribe(params => {
      this.load(params.get('q') ?? '');
    });
  }

  label(s?: PlantStatus) {
    if (!s || s.statusType === 'NoData') return 'Waiting';

    return s.statusType === 'Healthy'
      ? 'Healthy'
      : 'Needs care';
  }

  connectDevice(p: Plant): void {

    if (this.connectingPlantId()) return;

    this.connectingPlantId.set(p.id);
    this.connectionResult.set(null);

    this.svc.connectDevice(p.id).subscribe({

      next: (result) => {

        this.connectionResult.set({
          plantId: p.id,
          success: result.success,
          message: result.message
        });

        this.connectingPlantId.set(null);

      },

      error: (e) => {

        this.connectionResult.set({
          plantId: p.id,
          success: false,
          message: apiErrorMessage(
            e,
            'Could not connect device.'
          )
        });

        this.connectingPlantId.set(null);

      }

    });

  }

  remove(p: Plant) {

    if (!confirm(`Remove ${p.nickname} and its history?`)) {
      return;
    }

    this.svc.deletePlant(p.id).subscribe({

      next: () => this.load(),

      error: e => this.error.set(
        apiErrorMessage(e, 'Could not remove this plant.')
      )

    });

  }

  load(search = this.query()) {

    this.query.set(search.trim());
    this.error.set('');
    this.loading.set(true);

    forkJoin([
      this.svc.getMyPlants(search),
      this.svc.getPlantTypes()
    ]).subscribe({

      next: ([list, types]) => {

        // The API already filtered by nickname or plant type (typo tolerant, best match first).
        const rows = list.map(plant => ({
          plant,
          type: types.find(t => t.id === plant.plantTypeId)
        }));

        this.rows.set(rows);
        this.loading.set(false);

        rows.forEach(row => {

          this.svc.getLatest(row.plant.id)
            .pipe(catchError(() => of(null)))
            .subscribe(l => {

              if (l) {
                this.rows.update(old =>
                  old.map(x =>
                    x.plant.id === row.plant.id
                      ? { ...x, status: l.status }
                      : x
                  )
                );
              }

            });

        });

      },

      error: e => {

        this.error.set(
          apiErrorMessage(e, 'Could not load your plants.')
        );

        this.loading.set(false);

      }

    });

  }

}
