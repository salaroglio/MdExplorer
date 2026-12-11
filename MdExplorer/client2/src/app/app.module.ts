import { NgModule, APP_INITIALIZER } from '@angular/core';
import { BrowserModule } from '@angular/platform-browser';
import { Routes, RouterModule } from '@angular/router';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { HttpClientModule, HttpClient, HTTP_INTERCEPTORS } from '@angular/common/http';
import { LanguageService } from './services/language.service';
import { ConnectionIdInterceptor } from './interceptors/connection-id.interceptor';
import { GitQueueInterceptor } from './interceptors/git-queue.interceptor';
import { TranslateModule, TranslateLoader } from '@ngx-translate/core';
import { TranslateHttpLoader } from '@ngx-translate/http-loader';

export function HttpLoaderFactory(http: HttpClient) {
  return new TranslateHttpLoader(http, '/i18n/', '.json');
}


//import { AppRoutingModule } from './app-routing.module';
import { AppComponent } from './app.component';
import { MaterialModule } from "./shared/material.module";
import { BrowserAnimationsModule } from '@angular/platform-browser/animations';
import { ParsingProjectProvider } from './signalR/dialogs/parsing-project/parsing-project.provider';
import { ConnectionLostProvider } from './signalR/dialogs/connection-lost/connection-lost.provider';
import { PlantumlWorkingComponent } from './signalR/dialogs/plantuml-working/plantuml-working.component';
import { PlantumlWorkingProvider } from './signalR/dialogs/plantuml-working/plantuml-working.provider';
import { ShowFileSystemComponent } from './commons/components/show-file-system/show-file-system.component';
import { WaitingDialogComponent } from './commons/waitingdialog/waiting-dialog/waiting-dialog.component';
import { NewDirectoryComponent } from './commons/components/new-directory/new-directory.component';
import { RunCommandDialogComponent } from './commons/components/run-command-dialog/run-command-dialog.component';
import { OpeningApplicationComponent } from './signalR/dialogs/opening-application/opening-application.component';
import { OpeningApplicationProvider } from './signalR/dialogs/opening-application/opening-application.provider';
import { TitleBarComponent } from './components/title-bar/title-bar.component';
import { SearchBoxComponent } from './components/search-box/search-box.component';
import { CompatibilityModeBadgeComponent } from './md-explorer/components/compatibility-mode-badge/compatibility-mode-badge.component';
import { UnifiedSettingsDialogComponent } from './components/unified-settings-dialog/unified-settings-dialog.component';
import { TelegramSettingsComponent } from './components/telegram-settings/telegram-settings.component';
import { AppStoreSettingsDialogComponent } from './components/app-store-settings-dialog/app-store-settings-dialog.component';
import { ParticipantGemsModule } from './components/participant-gems/participant-gems.module';
import { LanguageLibraryModule } from './components/language-library/language-library.module';
import { MarkAssistantModule } from './mark-assistant/mark-assistant.module';
import { SetupGuideModule } from './components/setup-guide/setup-guide.module';


const routes: Routes = [
  {
    path: 'main',
    loadChildren: () => import('./md-explorer/md-explorer.module').then(m => m.MdExplorerModule),
    data: { animation: 'main' }
  },
  {
    path: 'projects', loadChildren: () => import('./projects/projects.module').then(m => m.ProjectsModule),
    data: { animation: 'projects' }
  },
  { path: '**', redirectTo: 'projects', data: { animation: 'projects' } }
];

import { GitUserDialogComponent } from './git/components/git-user-dialog/git-user-dialog.component';

@NgModule({
  declarations: [
    AppComponent,
    PlantumlWorkingComponent,
    ShowFileSystemComponent,
    WaitingDialogComponent,
    NewDirectoryComponent,
    OpeningApplicationComponent,
    TitleBarComponent,
    SearchBoxComponent,
    CompatibilityModeBadgeComponent,
    UnifiedSettingsDialogComponent,
    TelegramSettingsComponent,
    AppStoreSettingsDialogComponent,
    RunCommandDialogComponent,
    GitUserDialogComponent
  ],
  imports: [
    BrowserModule,
    RouterModule.forRoot(routes),
    MaterialModule,
    FormsModule,
    ReactiveFormsModule,
    BrowserAnimationsModule,
    HttpClientModule,
    TranslateModule.forRoot({
      defaultLanguage: 'en',
      loader: {
        provide: TranslateLoader,
        useFactory: HttpLoaderFactory,
        deps: [HttpClient]
      }
    }),
    ParticipantGemsModule,
    LanguageLibraryModule,
    MarkAssistantModule,
    SetupGuideModule,
  ],
  providers: [
    // the UI language comes from the backend before the first render (see LanguageService)
    { provide: APP_INITIALIZER, useFactory: (languages: LanguageService) => () => languages.init(), deps: [LanguageService], multi: true },
    ParsingProjectProvider,
    ConnectionLostProvider,
    PlantumlWorkingProvider,
    OpeningApplicationProvider,
    {
      provide: HTTP_INTERCEPTORS,
      useClass: ConnectionIdInterceptor,
      multi: true
    },
    {
      provide: HTTP_INTERCEPTORS,
      useClass: GitQueueInterceptor,
      multi: true
    }
  ],
  bootstrap: [AppComponent]
})
export class AppModule {
  constructor() {
    console.log('AppModuleConstructor');
  }
}
