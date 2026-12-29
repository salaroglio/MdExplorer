"use strict";
(self["webpackChunkclient2"] = self["webpackChunkclient2"] || []).push([["default-src_app_commons_components_confirm-dialog_confirm-dialog_component_ts-src_app_git_git-e6a4a1"],{

/***/ 8950:
/*!*******************************************************************************!*\
  !*** ./src/app/commons/components/confirm-dialog/confirm-dialog.component.ts ***!
  \*******************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "ConfirmDialogComponent": () => (/* binding */ ConfirmDialogComponent)
/* harmony export */ });
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @ngx-translate/core */ 8699);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);





class ConfirmDialogComponent {
  constructor(dialogRef, data, translate) {
    this.dialogRef = dialogRef;
    this.data = data;
    this.translate = translate;
    this.defaultCancel = this.translate.instant('CONFIRM_DIALOG.DEFAULT_CANCEL');
    this.defaultConfirm = this.translate.instant('CONFIRM_DIALOG.DEFAULT_CONFIRM');
  }
  onConfirm() {
    this.dialogRef.close(true);
  }
  onCancel() {
    this.dialogRef.close(false);
  }
  static {
    this.ɵfac = function ConfirmDialogComponent_Factory(t) {
      return new (t || ConfirmDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MAT_LEGACY_DIALOG_DATA), _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](_ngx_translate_core__WEBPACK_IMPORTED_MODULE_2__.TranslateService));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdefineComponent"]({
      type: ConfirmDialogComponent,
      selectors: [["app-confirm-dialog"]],
      decls: 10,
      vars: 4,
      consts: [["mat-dialog-title", ""], ["align", "end"], ["mat-button", "", 3, "click"], ["mat-raised-button", "", "color", "warn", 3, "click"]],
      template: function ConfirmDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "h2", 0);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](2, "mat-dialog-content")(3, "p");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](4);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](5, "mat-dialog-actions", 1)(6, "button", 2);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function ConfirmDialogComponent_Template_button_click_6_listener() {
            return ctx.onCancel();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](7);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](8, "button", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function ConfirmDialogComponent_Template_button_click_8_listener() {
            return ctx.onConfirm();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](9);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx.data.title);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx.data.message);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx.data.cancelText || ctx.defaultCancel);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx.data.confirmText || ctx.defaultConfirm);
        }
      },
      dependencies: [_angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_3__.MatLegacyButton, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogActions],
      styles: ["mat-dialog-content[_ngcontent-%COMP%]   p[_ngcontent-%COMP%] {\n      margin: 0;\n      font-size: 14px;\n    }\n    mat-dialog-actions[_ngcontent-%COMP%] {\n      padding: 16px 0 0 0;\n    }\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvY29tbW9ucy9jb21wb25lbnRzL2NvbmZpcm0tZGlhbG9nL2NvbmZpcm0tZGlhbG9nLmNvbXBvbmVudC50cyJdLCJuYW1lcyI6W10sIm1hcHBpbmdzIjoiO0lBQ0k7TUFDRSxTQUFTO01BQ1QsZUFBZTtJQUNqQjtJQUNBO01BQ0UsbUJBQW1CO0lBQ3JCIiwic291cmNlc0NvbnRlbnQiOlsiXG4gICAgbWF0LWRpYWxvZy1jb250ZW50IHAge1xuICAgICAgbWFyZ2luOiAwO1xuICAgICAgZm9udC1zaXplOiAxNHB4O1xuICAgIH1cbiAgICBtYXQtZGlhbG9nLWFjdGlvbnMge1xuICAgICAgcGFkZGluZzogMTZweCAwIDAgMDtcbiAgICB9XG4gICJdLCJzb3VyY2VSb290IjoiIn0= */"]
    });
  }
}

/***/ }),

/***/ 346:
/*!*****************************************************************************!*\
  !*** ./src/app/git/components/git-repo-picker/git-repo-picker.component.ts ***!
  \*****************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "GitRepoPickerComponent": () => (/* binding */ GitRepoPickerComponent)
/* harmony export */ });
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @ngx-translate/core */ 8699);





function GitRepoPickerComponent_div_0_button_5_span_5_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "span", 8);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const r_r2 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](r_r2.branch);
  }
}
function GitRepoPickerComponent_div_0_button_5_span_6_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "span", 9);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](2, 1, "CHANGES.DETACHED"));
  }
}
function GitRepoPickerComponent_div_0_button_5_Template(rf, ctx) {
  if (rf & 1) {
    const _r7 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "button", 4);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function GitRepoPickerComponent_div_0_button_5_Template_button_click_0_listener() {
      const restoredCtx = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r7);
      const r_r2 = restoredCtx.$implicit;
      const ctx_r6 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r6.pick(r_r2));
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](3, "span", 5);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](5, GitRepoPickerComponent_div_0_button_5_span_5_Template, 2, 1, "span", 6);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](6, GitRepoPickerComponent_div_0_button_5_span_6_Template, 3, 3, "span", 7);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const r_r2 = ctx.$implicit;
    const ctx_r1 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵclassProp"]("selected", r_r2 === ctx_r1.selected);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("disabled", ctx_r1.disabled);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵattribute"]("aria-selected", r_r2 === ctx_r1.selected);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](r_r2.isRoot ? "folder_special" : "account_tree");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](r_r2.label);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", r_r2.branch);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", r_r2.detached);
  }
}
function GitRepoPickerComponent_div_0_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "div", 1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](1, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](2, "span", 2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](5, GitRepoPickerComponent_div_0_button_5_Template, 7, 8, "button", 3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r0 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵattribute"]("aria-label", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](1, 4, "GITFLOW.REPOSITORY"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](4, 6, "GITFLOW.REPOSITORY"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngForOf", ctx_r0.repos)("ngForTrackBy", ctx_r0.trackByPath);
  }
}
/**
 * Il selettore del repository in testa ai dialoghi di cronologia e rami: una voce per
 * repository, col suo ramo. Senza, i due dialoghi mostravano solo il progetto e i submodule —
 * ognuno col suo ramo e la sua storia — restavano invisibili.
 */
class GitRepoPickerComponent {
  constructor() {
    this.repos = [];
    this.selected = null;
    this.disabled = false;
    this.selectedChange = new _angular_core__WEBPACK_IMPORTED_MODULE_0__.EventEmitter();
    this.trackByPath = (_, r) => r.path;
  }
  pick(repo) {
    if (this.disabled || repo === this.selected) return;
    this.selectedChange.emit(repo);
  }
  static {
    this.ɵfac = function GitRepoPickerComponent_Factory(t) {
      return new (t || GitRepoPickerComponent)();
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdefineComponent"]({
      type: GitRepoPickerComponent,
      selectors: [["app-git-repo-picker"]],
      inputs: {
        repos: "repos",
        selected: "selected",
        disabled: "disabled"
      },
      outputs: {
        selectedChange: "selectedChange"
      },
      decls: 1,
      vars: 1,
      consts: [["class", "repo-picker", "role", "tablist", 4, "ngIf"], ["role", "tablist", 1, "repo-picker"], [1, "picker-label"], ["type", "button", "class", "repo-choice", "role", "tab", 3, "selected", "disabled", "click", 4, "ngFor", "ngForOf", "ngForTrackBy"], ["type", "button", "role", "tab", 1, "repo-choice", 3, "disabled", "click"], [1, "choice-label"], ["class", "choice-branch", 4, "ngIf"], ["class", "choice-branch detached", 4, "ngIf"], [1, "choice-branch"], [1, "choice-branch", "detached"]],
      template: function GitRepoPickerComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](0, GitRepoPickerComponent_div_0_Template, 6, 8, "div", 0);
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx.repos.length > 1);
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_1__.NgForOf, _angular_common__WEBPACK_IMPORTED_MODULE_1__.NgIf, _angular_material_icon__WEBPACK_IMPORTED_MODULE_2__.MatIcon, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_3__.TranslatePipe],
      styles: [".repo-picker[_ngcontent-%COMP%] {\n  display: flex;\n  flex-wrap: wrap;\n  align-items: center;\n  gap: 6px;\n  margin-bottom: 12px;\n}\n\n.picker-label[_ngcontent-%COMP%] {\n  font-size: 12px;\n  color: var(--mde-text-secondary);\n  margin-right: 2px;\n}\n\n.repo-choice[_ngcontent-%COMP%] {\n  display: inline-flex;\n  align-items: center;\n  gap: 5px;\n  padding: 3px 10px 3px 7px;\n  border: 1px solid var(--mde-border-strong);\n  border-radius: 14px;\n  background: transparent;\n  color: var(--mde-text-primary);\n  font-size: 12px;\n  cursor: pointer;\n}\n.repo-choice[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 15px;\n  width: 15px;\n  height: 15px;\n  opacity: 0.7;\n}\n.repo-choice[_ngcontent-%COMP%]   .choice-label[_ngcontent-%COMP%] {\n  font-weight: 600;\n}\n.repo-choice[_ngcontent-%COMP%]   .choice-branch[_ngcontent-%COMP%] {\n  font-family: monospace;\n  font-size: 10.5px;\n  opacity: 0.7;\n}\n.repo-choice[_ngcontent-%COMP%]   .choice-branch.detached[_ngcontent-%COMP%] {\n  color: var(--mde-error-fg);\n  opacity: 1;\n}\n.repo-choice[_ngcontent-%COMP%]:hover:not([disabled]) {\n  background: var(--mde-bg-hover);\n}\n.repo-choice[disabled][_ngcontent-%COMP%] {\n  cursor: default;\n  opacity: 0.6;\n}\n.repo-choice.selected[_ngcontent-%COMP%] {\n  background: var(--mde-bg-tertiary);\n  border-color: var(--mde-accent-primary, var(--mde-text-primary));\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvZ2l0L2NvbXBvbmVudHMvZ2l0LXJlcG8tcGlja2VyL2dpdC1yZXBvLXBpY2tlci5jb21wb25lbnQuc2NzcyJdLCJuYW1lcyI6W10sIm1hcHBpbmdzIjoiQUFBQTtFQUNFLGFBQUE7RUFDQSxlQUFBO0VBQ0EsbUJBQUE7RUFDQSxRQUFBO0VBQ0EsbUJBQUE7QUFDRjs7QUFFQTtFQUNFLGVBQUE7RUFDQSxnQ0FBQTtFQUNBLGlCQUFBO0FBQ0Y7O0FBRUE7RUFDRSxvQkFBQTtFQUNBLG1CQUFBO0VBQ0EsUUFBQTtFQUNBLHlCQUFBO0VBQ0EsMENBQUE7RUFDQSxtQkFBQTtFQUNBLHVCQUFBO0VBQ0EsOEJBQUE7RUFDQSxlQUFBO0VBQ0EsZUFBQTtBQUNGO0FBQ0U7RUFBVyxlQUFBO0VBQWlCLFdBQUE7RUFBYSxZQUFBO0VBQWMsWUFBQTtBQUt6RDtBQUpFO0VBQWdCLGdCQUFBO0FBT2xCO0FBTkU7RUFDRSxzQkFBQTtFQUNBLGlCQUFBO0VBQ0EsWUFBQTtBQVFKO0FBTkk7RUFBYSwwQkFBQTtFQUE0QixVQUFBO0FBVTdDO0FBUEU7RUFBMEIsK0JBQUE7QUFVNUI7QUFURTtFQUFjLGVBQUE7RUFBaUIsWUFBQTtBQWFqQztBQVhFO0VBQ0Usa0NBQUE7RUFDQSxnRUFBQTtBQWFKIiwic291cmNlc0NvbnRlbnQiOlsiLnJlcG8tcGlja2VyIHtcbiAgZGlzcGxheTogZmxleDtcbiAgZmxleC13cmFwOiB3cmFwO1xuICBhbGlnbi1pdGVtczogY2VudGVyO1xuICBnYXA6IDZweDtcbiAgbWFyZ2luLWJvdHRvbTogMTJweDtcbn1cblxuLnBpY2tlci1sYWJlbCB7XG4gIGZvbnQtc2l6ZTogMTJweDtcbiAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7XG4gIG1hcmdpbi1yaWdodDogMnB4O1xufVxuXG4ucmVwby1jaG9pY2Uge1xuICBkaXNwbGF5OiBpbmxpbmUtZmxleDtcbiAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAgZ2FwOiA1cHg7XG4gIHBhZGRpbmc6IDNweCAxMHB4IDNweCA3cHg7XG4gIGJvcmRlcjogMXB4IHNvbGlkIHZhcigtLW1kZS1ib3JkZXItc3Ryb25nKTtcbiAgYm9yZGVyLXJhZGl1czogMTRweDtcbiAgYmFja2dyb3VuZDogdHJhbnNwYXJlbnQ7XG4gIGNvbG9yOiB2YXIoLS1tZGUtdGV4dC1wcmltYXJ5KTtcbiAgZm9udC1zaXplOiAxMnB4O1xuICBjdXJzb3I6IHBvaW50ZXI7XG5cbiAgbWF0LWljb24geyBmb250LXNpemU6IDE1cHg7IHdpZHRoOiAxNXB4OyBoZWlnaHQ6IDE1cHg7IG9wYWNpdHk6IC43OyB9XG4gIC5jaG9pY2UtbGFiZWwgeyBmb250LXdlaWdodDogNjAwOyB9XG4gIC5jaG9pY2UtYnJhbmNoIHtcbiAgICBmb250LWZhbWlseTogbW9ub3NwYWNlO1xuICAgIGZvbnQtc2l6ZTogMTAuNXB4O1xuICAgIG9wYWNpdHk6IC43O1xuXG4gICAgJi5kZXRhY2hlZCB7IGNvbG9yOiB2YXIoLS1tZGUtZXJyb3ItZmcpOyBvcGFjaXR5OiAxOyB9XG4gIH1cblxuICAmOmhvdmVyOm5vdChbZGlzYWJsZWRdKSB7IGJhY2tncm91bmQ6IHZhcigtLW1kZS1iZy1ob3Zlcik7IH1cbiAgJltkaXNhYmxlZF0geyBjdXJzb3I6IGRlZmF1bHQ7IG9wYWNpdHk6IC42OyB9XG5cbiAgJi5zZWxlY3RlZCB7XG4gICAgYmFja2dyb3VuZDogdmFyKC0tbWRlLWJnLXRlcnRpYXJ5KTtcbiAgICBib3JkZXItY29sb3I6IHZhcigtLW1kZS1hY2NlbnQtcHJpbWFyeSwgdmFyKC0tbWRlLXRleHQtcHJpbWFyeSkpO1xuICB9XG59XG4iXSwic291cmNlUm9vdCI6IiJ9 */"]
    });
  }
}

/***/ }),

/***/ 4386:
/*!**************************************************************************************!*\
  !*** ./src/app/git/dialogs/commit-message-dialog/commit-message-dialog.component.ts ***!
  \**************************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "CommitMessageDialogComponent": () => (/* binding */ CommitMessageDialogComponent)
/* harmony export */ });
/* harmony import */ var _home_carlo_Documents_sviluppo_MdExplorer_MdExplorer_client2_node_modules_babel_runtime_helpers_esm_asyncToGenerator_js__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ./node_modules/@babel/runtime/helpers/esm/asyncToGenerator.js */ 1670);
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! rxjs */ 4363);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _angular_common_http__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! @angular/common/http */ 8987);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @ngx-translate/core */ 8699);
/* harmony import */ var _services_ai_chat_service__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! ../../../services/ai-chat.service */ 9109);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! @angular/material/legacy-form-field */ 1204);
/* harmony import */ var _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! @angular/material/legacy-input */ 2044);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_10__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_11__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_12__ = __webpack_require__(/*! @angular/material/legacy-progress-spinner */ 7578);
/* harmony import */ var _angular_forms__WEBPACK_IMPORTED_MODULE_13__ = __webpack_require__(/*! @angular/forms */ 2508);















function CommitMessageDialogComponent_mat_spinner_32_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelement"](0, "mat-spinner", 15);
  }
}
function CommitMessageDialogComponent_div_33_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "div", 16)(1, "mat-icon", 17);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r1 = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](ctx_r1.aiSourcePoints > 0 ? "history" : "info");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate1"](" ", ctx_r1.aiSource, " ");
  }
}
function CommitMessageDialogComponent_div_34_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "div", 18)(1, "mat-icon", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](2, "warning");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r2 = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate1"](" ", ctx_r2.aiError, " ");
  }
}
class CommitMessageDialogComponent {
  constructor(dialogRef, data, http, translate, aiChat) {
    this.dialogRef = dialogRef;
    this.data = data;
    this.http = http;
    this.translate = translate;
    this.aiChat = aiChat;
    /** The Conventional Commits header: the line `git log --oneline` shows. */
    this.commitTitle = '';
    /** The body: one bullet per activity being recorded (user's decision, 19/11/2026). */
    this.commitBody = '';
    this.maxTitleLength = 72;
    this.isGeneratingMessage = false;
    this.aiError = null;
    /** Da dove viene la descrizione generata: i punti delle chat del ramo dopo l'ultimo commit, o le sole modifiche. */
    this.aiSource = null;
    this.aiSourcePoints = 0;
    this.setMessage(data.defaultMessage || this.translate.instant('GIT_COMMIT.DEFAULT_MSG'));
  }
  /** Title, blank line, body — the shape git expects; the body only when there is one. */
  get commitMessage() {
    const title = (this.commitTitle || '').trim();
    const body = (this.commitBody || '').replace(/\s+$/, '');
    return body.trim() ? `${title}\n\n${body}` : title;
  }
  /** First line → title; what follows the blank line → body. */
  setMessage(message) {
    const lines = (message || '').replace(/\r\n?/g, '\n').split('\n');
    this.commitTitle = (lines.shift() || '').trim();
    while (lines.length && !lines[0].trim()) lines.shift();
    this.commitBody = lines.join('\n').replace(/\s+$/, '');
  }
  onCancel() {
    this.dialogRef.close(null);
  }
  onConfirm() {
    if (this.commitTitle && this.commitTitle.trim()) {
      this.dialogRef.close(this.commitMessage);
    }
  }
  /**
   * The message is written by MarkAgent in the MarkAgent tab's own session (a channel of the AI
   * chat): the agent that did the work, or talked about it, knows the WHY. The server gives the
   * prompt with the changes and cleans the answer; no other engine, no generic message in its place.
   * Sprint: docs-internal/Sprints/2026-09-25-Commit-AI-Sessione-Del-Tab.md
   */
  generateWithAi() {
    var _this = this;
    return (0,_home_carlo_Documents_sviluppo_MdExplorer_MdExplorer_client2_node_modules_babel_runtime_helpers_esm_asyncToGenerator_js__WEBPACK_IMPORTED_MODULE_0__["default"])(function* () {
      if (!_this.data.projectPath) {
        _this.aiError = _this.translate.instant('GIT_COMMIT.NO_PROJECT_PATH');
        return;
      }
      _this.isGeneratingMessage = true;
      _this.aiError = null;
      _this.aiSource = null;
      try {
        const built = yield (0,rxjs__WEBPACK_IMPORTED_MODULE_3__.firstValueFrom)(_this.http.post('/api/GitAi/commit-prompt', {
          projectPath: _this.data.projectPath,
          language: _this.translate.currentLang || _this.translate.defaultLang || 'en'
        }));
        if (built.noChanges || !built.prompt) {
          _this.aiError = built.message || _this.translate.instant('GIT_COMMIT.GENERATION_ERROR');
          return;
        }
        const raw = yield _this.aiChat.askOnChannel(`git-commit-${Date.now()}`, built.prompt);
        const cleaned = yield (0,rxjs__WEBPACK_IMPORTED_MODULE_3__.firstValueFrom)(_this.http.post('/api/GitAi/clean-commit-message', {
          raw
        }));
        _this.setMessage(cleaned.message);
        _this.aiSourcePoints = built.chatPoints ?? 0;
        _this.aiSource = _this.aiSourcePoints > 0 ? _this.translate.instant('GIT_COMMIT.FROM_CHAT_POINTS', {
          count: _this.aiSourcePoints
        }) : _this.translate.instant('GIT_COMMIT.FROM_CHANGES_ONLY');
      } catch (err) {
        console.error('Error generating commit message:', err);
        _this.aiError = err?.error?.error || err?.message || _this.translate.instant('GIT_COMMIT.GENERATION_ERROR');
      } finally {
        _this.isGeneratingMessage = false;
      }
    })();
  }
  static {
    this.ɵfac = function CommitMessageDialogComponent_Factory(t) {
      return new (t || CommitMessageDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MAT_LEGACY_DIALOG_DATA), _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_angular_common_http__WEBPACK_IMPORTED_MODULE_5__.HttpClient), _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_ngx_translate_core__WEBPACK_IMPORTED_MODULE_6__.TranslateService), _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_services_ai_chat_service__WEBPACK_IMPORTED_MODULE_1__.AiChatService));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdefineComponent"]({
      type: CommitMessageDialogComponent,
      selectors: [["app-commit-message-dialog"]],
      decls: 41,
      vars: 42,
      consts: [["mat-dialog-title", ""], ["for", "commit-title", 1, "commit-field-label"], ["appearance", "outline", 1, "commit-field"], ["id", "commit-title", "matInput", "", "cdkFocusInitial", "", 3, "ngModel", "placeholder", "disabled", "ngModelChange", "keydown.enter"], ["align", "end"], ["for", "commit-body", 1, "commit-field-label"], ["id", "commit-body", "matInput", "", "rows", "10", 3, "ngModel", "placeholder", "disabled", "ngModelChange", "keydown.enter"], [1, "commit-ai-row"], ["mat-stroked-button", "", "color", "accent", 3, "disabled", "click"], [1, "commit-ai-icon"], ["diameter", "20", "strokeWidth", "2", 4, "ngIf"], ["class", "ai-source-message", 4, "ngIf"], ["class", "ai-error-message", 4, "ngIf"], ["mat-button", "", 3, "click"], ["mat-raised-button", "", "color", "primary", 3, "disabled", "click"], ["diameter", "20", "strokeWidth", "2"], [1, "ai-source-message"], ["inline", "", 1, "ai-source-icon"], [1, "ai-error-message"], [1, "ai-error-icon"]],
      template: function CommitMessageDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "h2", 0);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](2, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](3, "mat-dialog-content")(4, "label", 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](5);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](6, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](7, "mat-form-field", 2)(8, "input", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("ngModelChange", function CommitMessageDialogComponent_Template_input_ngModelChange_8_listener($event) {
            return ctx.commitTitle = $event;
          })("keydown.enter", function CommitMessageDialogComponent_Template_input_keydown_enter_8_listener($event) {
            return $event.ctrlKey && ctx.onConfirm();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](9, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](10, "mat-hint");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](11);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](12, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](13, "mat-hint", 4);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](14);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](15, "label", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](16);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](17, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](18, "mat-form-field", 2)(19, "textarea", 6);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("ngModelChange", function CommitMessageDialogComponent_Template_textarea_ngModelChange_19_listener($event) {
            return ctx.commitBody = $event;
          })("keydown.enter", function CommitMessageDialogComponent_Template_textarea_keydown_enter_19_listener($event) {
            return $event.ctrlKey && ctx.onConfirm();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](20, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](21, "    ");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](22, "mat-hint");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](23);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](24, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](25, "div", 7)(26, "button", 8);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("click", function CommitMessageDialogComponent_Template_button_click_26_listener() {
            return ctx.generateWithAi();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](27, "mat-icon", 9);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](28, "smart_toy");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](29);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](30, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](31, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](32, CommitMessageDialogComponent_mat_spinner_32_Template, 1, 0, "mat-spinner", 10);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](33, CommitMessageDialogComponent_div_33_Template, 4, 2, "div", 11);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](34, CommitMessageDialogComponent_div_34_Template, 4, 1, "div", 12);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](35, "mat-dialog-actions", 4)(36, "button", 13);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("click", function CommitMessageDialogComponent_Template_button_click_36_listener() {
            return ctx.onCancel();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](37);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](38, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](39, "button", 14);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("click", function CommitMessageDialogComponent_Template_button_click_39_listener() {
            return ctx.onConfirm();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](40, " Commit ");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](2, 22, "GIT_COMMIT.TITLE"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](4);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](6, 24, "GIT_COMMIT.TITLE_LABEL"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngModel", ctx.commitTitle)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](9, 26, "GIT_COMMIT.TITLE_PLACEHOLDER"))("disabled", ctx.isGeneratingMessage);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](12, 28, "GIT_COMMIT.TITLE_HINT"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵclassProp"]("title-too-long", ctx.commitTitle.length > ctx.maxTitleLength);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate2"]("", ctx.commitTitle.length, " / ", ctx.maxTitleLength, "");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](17, 30, "GIT_COMMIT.BODY_LABEL"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngModel", ctx.commitBody)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](20, 32, "GIT_COMMIT.BODY_PLACEHOLDER"))("disabled", ctx.isGeneratingMessage);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](4);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](24, 34, "GIT_COMMIT.HINT"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("disabled", ctx.isGeneratingMessage);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate1"](" ", ctx.isGeneratingMessage ? _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](30, 36, "GIT_COMMIT.GENERATING") : _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](31, 38, "GIT_COMMIT.GENERATE_AI"), " ");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.isGeneratingMessage);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.aiSource);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.aiError);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](38, 40, "COMMON.CANCEL"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("disabled", !ctx.commitTitle || !ctx.commitTitle.trim() || ctx.isGeneratingMessage);
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_7__.NgIf, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_8__.MatLegacyFormField, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_8__.MatLegacyHint, _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_9__.MatLegacyInput, _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_10__.MatLegacyButton, _angular_material_icon__WEBPACK_IMPORTED_MODULE_11__.MatIcon, _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_12__.MatLegacyProgressSpinner, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogActions, _angular_forms__WEBPACK_IMPORTED_MODULE_13__.DefaultValueAccessor, _angular_forms__WEBPACK_IMPORTED_MODULE_13__.NgControlStatus, _angular_forms__WEBPACK_IMPORTED_MODULE_13__.NgModel, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_6__.TranslatePipe],
      styles: [".mat-dialog-container {\n  padding: 24px;\n}\n\nmat-dialog-content[_ngcontent-%COMP%] {\n  margin: 20px 0;\n}\n\nmat-form-field[_ngcontent-%COMP%] {\n  font-size: 14px;\n}\n\ntextarea[_ngcontent-%COMP%] {\n  font-family: monospace;\n  font-size: 14px;\n}\n\nmat-dialog-actions[_ngcontent-%COMP%] {\n  margin-top: 16px;\n  padding: 0;\n}\n\n.ai-error-message[_ngcontent-%COMP%] {\n  color: var(--mde-error-fg);\n}\n\n.commit-field-label[_ngcontent-%COMP%] {\n  display: block;\n  margin: 8px 0 4px;\n  font-weight: 500;\n}\n\n.commit-field[_ngcontent-%COMP%] {\n  width: 100%;\n}\n\n.title-too-long[_ngcontent-%COMP%] {\n  color: var(--mde-error-fg);\n}\n\n.commit-ai-row[_ngcontent-%COMP%] {\n  margin-top: 16px;\n  display: flex;\n  align-items: center;\n  gap: 8px;\n}\n\n.commit-ai-icon[_ngcontent-%COMP%] {\n  margin-right: 4px;\n}\n\n.ai-error-message[_ngcontent-%COMP%] {\n  margin-top: 8px;\n  font-size: 12px;\n}\n\n.ai-error-icon[_ngcontent-%COMP%] {\n  font-size: 16px;\n  vertical-align: middle;\n}\n\n.ai-source-message[_ngcontent-%COMP%] {\n  margin-top: 8px;\n  font-size: 12px;\n  color: var(--mde-text-secondary);\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvZ2l0L2RpYWxvZ3MvY29tbWl0LW1lc3NhZ2UtZGlhbG9nL2NvbW1pdC1tZXNzYWdlLWRpYWxvZy5jb21wb25lbnQuc2NzcyJdLCJuYW1lcyI6W10sIm1hcHBpbmdzIjoiQUFBQTtFQUNFLGFBQUE7QUFDRjs7QUFFQTtFQUNFLGNBQUE7QUFDRjs7QUFFQTtFQUNFLGVBQUE7QUFDRjs7QUFFQTtFQUNFLHNCQUFBO0VBQ0EsZUFBQTtBQUNGOztBQUVBO0VBQ0UsZ0JBQUE7RUFDQSxVQUFBO0FBQ0Y7O0FBR0E7RUFDRSwwQkFBQTtBQUFGOztBQUdBO0VBQ0UsY0FBQTtFQUNBLGlCQUFBO0VBQ0EsZ0JBQUE7QUFBRjs7QUFHQTtFQUNFLFdBQUE7QUFBRjs7QUFHQTtFQUNFLDBCQUFBO0FBQUY7O0FBR0E7RUFDRSxnQkFBQTtFQUNBLGFBQUE7RUFDQSxtQkFBQTtFQUNBLFFBQUE7QUFBRjs7QUFHQTtFQUNFLGlCQUFBO0FBQUY7O0FBR0E7RUFDRSxlQUFBO0VBQ0EsZUFBQTtBQUFGOztBQUdBO0VBQ0UsZUFBQTtFQUNBLHNCQUFBO0FBQUY7O0FBSUE7RUFDRSxlQUFBO0VBQ0EsZUFBQTtFQUNBLGdDQUFBO0FBREYiLCJzb3VyY2VzQ29udGVudCI6WyI6Om5nLWRlZXAgLm1hdC1kaWFsb2ctY29udGFpbmVyIHtcbiAgcGFkZGluZzogMjRweDtcbn1cblxubWF0LWRpYWxvZy1jb250ZW50IHtcbiAgbWFyZ2luOiAyMHB4IDA7XG59XG5cbm1hdC1mb3JtLWZpZWxkIHtcbiAgZm9udC1zaXplOiAxNHB4O1xufVxuXG50ZXh0YXJlYSB7XG4gIGZvbnQtZmFtaWx5OiBtb25vc3BhY2U7XG4gIGZvbnQtc2l6ZTogMTRweDtcbn1cblxubWF0LWRpYWxvZy1hY3Rpb25zIHtcbiAgbWFyZ2luLXRvcDogMTZweDtcbiAgcGFkZGluZzogMDtcbn1cblxuLy8gQ29sb3JlIHNwb3N0YXRvIGRhbGxvIHN0aWxlIGlubGluZSBkZWwgdGVtcGxhdGVcbi5haS1lcnJvci1tZXNzYWdlIHtcbiAgY29sb3I6IHZhcigtLW1kZS1lcnJvci1mZyk7XG59XG4vLyBUaXRvbG8gZSBkZXNjcml6aW9uZSBzZXBhcmF0aSAoMTkvMTEvMjAyNik6IGV0aWNoZXR0YSBlc3BsaWNpdGEgc29wcmEgb2duaSBjYW1wby5cbi5jb21taXQtZmllbGQtbGFiZWwge1xuICBkaXNwbGF5OiBibG9jaztcbiAgbWFyZ2luOiA4cHggMCA0cHg7XG4gIGZvbnQtd2VpZ2h0OiA1MDA7XG59XG5cbi5jb21taXQtZmllbGQge1xuICB3aWR0aDogMTAwJTtcbn1cblxuLnRpdGxlLXRvby1sb25nIHtcbiAgY29sb3I6IHZhcigtLW1kZS1lcnJvci1mZyk7XG59XG5cbi5jb21taXQtYWktcm93IHtcbiAgbWFyZ2luLXRvcDogMTZweDtcbiAgZGlzcGxheTogZmxleDtcbiAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAgZ2FwOiA4cHg7XG59XG5cbi5jb21taXQtYWktaWNvbiB7XG4gIG1hcmdpbi1yaWdodDogNHB4O1xufVxuXG4uYWktZXJyb3ItbWVzc2FnZSB7XG4gIG1hcmdpbi10b3A6IDhweDtcbiAgZm9udC1zaXplOiAxMnB4O1xufVxuXG4uYWktZXJyb3ItaWNvbiB7XG4gIGZvbnQtc2l6ZTogMTZweDtcbiAgdmVydGljYWwtYWxpZ246IG1pZGRsZTtcbn1cblxuLy8gRGEgZG92ZSB2aWVuZSBsYSBkZXNjcml6aW9uZSBnZW5lcmF0YSAocHVudGkgZGVsbGUgY2hhdCBkZWwgcmFtbywgbyBzb2xlIG1vZGlmaWNoZSkuXG4uYWktc291cmNlLW1lc3NhZ2Uge1xuICBtYXJnaW4tdG9wOiA4cHg7XG4gIGZvbnQtc2l6ZTogMTJweDtcbiAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7XG59XG4iXSwic291cmNlUm9vdCI6IiJ9 */"]
    });
  }
}

/***/ }),

/***/ 9349:
/*!********************************************************************************************!*\
  !*** ./src/app/git/dialogs/git-add-submodule-dialog/git-add-submodule-dialog.component.ts ***!
  \********************************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "GitAddSubmoduleDialogComponent": () => (/* binding */ GitAddSubmoduleDialogComponent)
/* harmony export */ });
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _services_gitservice_service__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ../../services/gitservice.service */ 7224);
/* harmony import */ var _angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @angular/material/legacy-snack-bar */ 7402);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! @ngx-translate/core */ 8699);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @angular/material/legacy-form-field */ 1204);
/* harmony import */ var _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! @angular/material/legacy-input */ 2044);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_10__ = __webpack_require__(/*! @angular/material/legacy-progress-spinner */ 7578);
/* harmony import */ var _angular_forms__WEBPACK_IMPORTED_MODULE_11__ = __webpack_require__(/*! @angular/forms */ 2508);













function GitAddSubmoduleDialogComponent_mat_error_14_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](0, "mat-error");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](2, 1, "GIT_SUBMODULE.URL_INVALID"));
  }
}
function GitAddSubmoduleDialogComponent_div_15_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](0, "div", 18)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r1 = _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵclassProp"]("validation-ok", ctx_r1.validationOk)("validation-fail", !ctx_r1.validationOk);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](ctx_r1.validationOk ? "check_circle" : "warning");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](ctx_r1.validationMessage);
  }
}
function GitAddSubmoduleDialogComponent_mat_error_24_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](0, "mat-error");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](2, 1, "GIT_SUBMODULE.DEST_INVALID"));
  }
}
function GitAddSubmoduleDialogComponent_div_31_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](0, "div", 19)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](2, "error");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r3 = _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](ctx_r3.error);
  }
}
function GitAddSubmoduleDialogComponent_div_32_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](0, "div", 20);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelement"](1, "mat-spinner", 21);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](2, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](4, 1, "GIT_SUBMODULE.ADDING"));
  }
}
function GitAddSubmoduleDialogComponent_mat_icon_38_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](0, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](1, "travel_explore");
    _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
  }
}
class GitAddSubmoduleDialogComponent {
  constructor(dialogRef, data, gitService, snackBar, translate) {
    this.dialogRef = dialogRef;
    this.data = data;
    this.gitService = gitService;
    this.snackBar = snackBar;
    this.translate = translate;
    this.repoUrl = '';
    this.destinationPath = '';
    this.branch = '';
    this.isAdding = false;
    this.isValidating = false;
    this.error = '';
    this.validationMessage = '';
    this.validationOk = false;
    // Once the user edits the destination manually, stop auto-deriving it from the URL
    this.destinationTouched = false;
    this.urlPattern = /^(https?:\/\/.+|git@[^:]+:.+|ssh:\/\/.+)$/;
  }
  onUrlChange() {
    this.error = '';
    this.validationMessage = '';
    this.validationOk = false;
    if (!this.destinationTouched && this.isUrlValid()) {
      this.destinationPath = this.deriveRepoName(this.repoUrl);
    }
  }
  onDestinationInput() {
    this.destinationTouched = true;
    this.error = '';
  }
  isUrlValid() {
    return this.urlPattern.test(this.repoUrl.trim());
  }
  isDestinationValid() {
    const dest = this.destinationPath.trim();
    if (!dest) {
      return false;
    }
    // No absolute paths (drive letter or leading slash/backslash), no .. segments
    if (/^[A-Za-z]:/.test(dest) || /^[/\\]/.test(dest)) {
      return false;
    }
    return !dest.split(/[/\\]/).some(segment => segment === '..');
  }
  isFormValid() {
    return this.isUrlValid() && this.isDestinationValid();
  }
  validateUrl() {
    if (!this.repoUrl.trim()) {
      return;
    }
    this.isValidating = true;
    this.validationMessage = '';
    this.validationOk = false;
    this.gitService.validateRemoteUrl(this.repoUrl.trim()).subscribe(result => {
      this.isValidating = false;
      if (result.isReachable) {
        this.validationOk = true;
        this.validationMessage = this.translate.instant('GIT_SUBMODULE.URL_REACHABLE', {
          count: result.referenceCount || 0
        });
      } else {
        this.validationMessage = result.error || this.translate.instant('GIT_SUBMODULE.URL_UNREACHABLE');
      }
    });
  }
  onAdd() {
    if (!this.isFormValid() || this.isAdding) {
      return;
    }
    this.isAdding = true;
    this.error = '';
    this.gitService.addSubmodule(this.data.projectPath, this.repoUrl.trim(), this.destinationPath.trim(), this.branch.trim() || undefined, this.data.connectionId).subscribe(response => {
      this.isAdding = false;
      if (response.success) {
        this.snackBar.open(response.message || this.translate.instant('GIT_SUBMODULE.SUCCESS'), 'OK', {
          duration: 4000,
          verticalPosition: 'top',
          panelClass: ['success-snackbar']
        });
        this.dialogRef.close(true);
      } else {
        this.error = response.error || this.translate.instant('COMMON.ERROR');
      }
    });
  }
  onCancel() {
    this.dialogRef.close(false);
  }
  deriveRepoName(url) {
    // Last segment after '/' (or after ':' for scp-style git@host:org/repo.git), without .git
    const trimmed = url.trim().replace(/\/+$/, '');
    const lastSlash = Math.max(trimmed.lastIndexOf('/'), trimmed.lastIndexOf(':'));
    const segment = lastSlash >= 0 ? trimmed.substring(lastSlash + 1) : trimmed;
    return segment.replace(/\.git$/i, '');
  }
  static {
    this.ɵfac = function GitAddSubmoduleDialogComponent_Factory(t) {
      return new (t || GitAddSubmoduleDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_2__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_2__.MAT_LEGACY_DIALOG_DATA), _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵdirectiveInject"](_services_gitservice_service__WEBPACK_IMPORTED_MODULE_0__.GITService), _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵdirectiveInject"](_angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_3__.MatLegacySnackBar), _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵdirectiveInject"](_ngx_translate_core__WEBPACK_IMPORTED_MODULE_4__.TranslateService));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵdefineComponent"]({
      type: GitAddSubmoduleDialogComponent,
      selectors: [["app-git-add-submodule-dialog"]],
      decls: 46,
      vars: 45,
      consts: [["mat-dialog-title", "", 1, "dialog-title"], [1, "dialog-content"], [1, "dialog-description"], ["for", "submodule-url", 1, "field-label"], ["appearance", "outline", 1, "full-width"], ["id", "submodule-url", "matInput", "", "placeholder", "https://github.com/org/repo.git", "required", "", 3, "ngModel", "disabled", "ngModelChange"], [4, "ngIf"], ["class", "validation-message", 3, "validation-ok", "validation-fail", 4, "ngIf"], ["for", "submodule-dest", 1, "field-label"], ["id", "submodule-dest", "matInput", "", "required", "", 3, "ngModel", "disabled", "ngModelChange", "input"], ["for", "submodule-branch", 1, "field-label"], ["id", "submodule-branch", "matInput", "", 3, "ngModel", "disabled", "placeholder", "ngModelChange"], ["class", "error-box", 4, "ngIf"], ["class", "progress-box", 4, "ngIf"], ["align", "end"], ["mat-button", "", 3, "disabled", "click"], ["mat-stroked-button", "", 3, "disabled", "click"], ["mat-raised-button", "", "color", "primary", 3, "disabled", "click"], [1, "validation-message"], [1, "error-box"], [1, "progress-box"], ["diameter", "28"]],
      template: function GitAddSubmoduleDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](0, "h2", 0)(1, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](2, "library_add");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](4, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](5, "mat-dialog-content", 1)(6, "p", 2);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](7);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](8, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](9, "label", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](10);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](11, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](12, "mat-form-field", 4)(13, "input", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵlistener"]("ngModelChange", function GitAddSubmoduleDialogComponent_Template_input_ngModelChange_13_listener($event) {
            return ctx.repoUrl = $event;
          })("ngModelChange", function GitAddSubmoduleDialogComponent_Template_input_ngModelChange_13_listener() {
            return ctx.onUrlChange();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtemplate"](14, GitAddSubmoduleDialogComponent_mat_error_14_Template, 3, 3, "mat-error", 6);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtemplate"](15, GitAddSubmoduleDialogComponent_div_15_Template, 5, 6, "div", 7);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](16, "label", 8);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](17);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](18, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](19, "mat-form-field", 4)(20, "input", 9);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵlistener"]("ngModelChange", function GitAddSubmoduleDialogComponent_Template_input_ngModelChange_20_listener($event) {
            return ctx.destinationPath = $event;
          })("input", function GitAddSubmoduleDialogComponent_Template_input_input_20_listener() {
            return ctx.onDestinationInput();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](21, "mat-hint");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](22);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](23, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtemplate"](24, GitAddSubmoduleDialogComponent_mat_error_24_Template, 3, 3, "mat-error", 6);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](25, "label", 10);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](26);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](27, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](28, "mat-form-field", 4)(29, "input", 11);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵlistener"]("ngModelChange", function GitAddSubmoduleDialogComponent_Template_input_ngModelChange_29_listener($event) {
            return ctx.branch = $event;
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](30, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtemplate"](31, GitAddSubmoduleDialogComponent_div_31_Template, 5, 1, "div", 12);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtemplate"](32, GitAddSubmoduleDialogComponent_div_32_Template, 5, 3, "div", 13);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](33, "mat-dialog-actions", 14)(34, "button", 15);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵlistener"]("click", function GitAddSubmoduleDialogComponent_Template_button_click_34_listener() {
            return ctx.onCancel();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](35);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](36, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](37, "button", 16);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵlistener"]("click", function GitAddSubmoduleDialogComponent_Template_button_click_37_listener() {
            return ctx.validateUrl();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtemplate"](38, GitAddSubmoduleDialogComponent_mat_icon_38_Template, 2, 0, "mat-icon", 6);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](39);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](40, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](41, "button", 17);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵlistener"]("click", function GitAddSubmoduleDialogComponent_Template_button_click_41_listener() {
            return ctx.onAdd();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementStart"](42, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](43, "library_add");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtext"](44);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipe"](45, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵelementEnd"]()();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](4, 25, "GIT_SUBMODULE.TITLE"), "\n");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](4);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](8, 27, "GIT_SUBMODULE.DESCRIPTION"));
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](11, 29, "GIT_SUBMODULE.URL_LABEL"));
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("ngModel", ctx.repoUrl)("disabled", ctx.isAdding);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("ngIf", ctx.repoUrl && !ctx.isUrlValid());
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("ngIf", ctx.validationMessage);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](18, 31, "GIT_SUBMODULE.DEST_LABEL"));
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("ngModel", ctx.destinationPath)("disabled", ctx.isAdding);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](23, 33, "GIT_SUBMODULE.DEST_HINT"));
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("ngIf", ctx.destinationPath && !ctx.isDestinationValid());
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](27, 35, "GIT_SUBMODULE.BRANCH_LABEL"));
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("ngModel", ctx.branch)("disabled", ctx.isAdding)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](30, 37, "GIT_SUBMODULE.BRANCH_PLACEHOLDER"));
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("ngIf", ctx.error);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("ngIf", ctx.isAdding);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("disabled", ctx.isAdding);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](36, 39, "COMMON.CANCEL"), " ");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("disabled", !ctx.repoUrl || ctx.isValidating || ctx.isAdding);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("ngIf", !ctx.isValidating);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](40, 41, "GIT_SUBMODULE.VALIDATE_BTN"), " ");
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵproperty"]("disabled", !ctx.isFormValid() || ctx.isAdding);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵpipeBind1"](45, 43, "GIT_SUBMODULE.ADD_BTN"), " ");
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_5__.NgIf, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_6__.MatLegacyError, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_6__.MatLegacyFormField, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_6__.MatLegacyHint, _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_7__.MatLegacyInput, _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_8__.MatLegacyButton, _angular_material_icon__WEBPACK_IMPORTED_MODULE_9__.MatIcon, _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_10__.MatLegacyProgressSpinner, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_2__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_2__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_2__.MatLegacyDialogActions, _angular_forms__WEBPACK_IMPORTED_MODULE_11__.DefaultValueAccessor, _angular_forms__WEBPACK_IMPORTED_MODULE_11__.NgControlStatus, _angular_forms__WEBPACK_IMPORTED_MODULE_11__.RequiredValidator, _angular_forms__WEBPACK_IMPORTED_MODULE_11__.NgModel, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_4__.TranslatePipe],
      styles: [".dialog-title[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n}\n.dialog-title[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: #1976d2;\n}\n\n.dialog-content[_ngcontent-%COMP%] {\n  min-width: 480px;\n}\n\n.dialog-description[_ngcontent-%COMP%] {\n  margin: 0 0 16px 0;\n  opacity: 0.7;\n  font-size: 13px;\n}\n\n.field-label[_ngcontent-%COMP%] {\n  display: block;\n  font-size: 13px;\n  font-weight: 500;\n  margin-bottom: 4px;\n}\n\n.full-width[_ngcontent-%COMP%] {\n  width: 100%;\n}\n\n.validation-message[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 6px;\n  font-size: 13px;\n  margin: -12px 0 12px 0;\n}\n.validation-message[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 18px;\n  width: 18px;\n  height: 18px;\n}\n.validation-message.validation-ok[_ngcontent-%COMP%] {\n  color: #2e7d32;\n}\n.validation-message.validation-fail[_ngcontent-%COMP%] {\n  color: #ef6c00;\n}\n\n.error-box[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: flex-start;\n  gap: 8px;\n  background: rgba(244, 67, 54, 0.08);\n  border: 1px solid rgba(244, 67, 54, 0.4);\n  border-radius: 4px;\n  padding: 10px 12px;\n  margin-top: 8px;\n  color: #c62828;\n  font-size: 13px;\n  word-break: break-word;\n}\n.error-box[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  flex-shrink: 0;\n  font-size: 20px;\n  width: 20px;\n  height: 20px;\n}\n\n.progress-box[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 12px;\n  margin-top: 12px;\n  font-size: 13px;\n  opacity: 0.8;\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvZ2l0L2RpYWxvZ3MvZ2l0LWFkZC1zdWJtb2R1bGUtZGlhbG9nL2dpdC1hZGQtc3VibW9kdWxlLWRpYWxvZy5jb21wb25lbnQuc2NzcyJdLCJuYW1lcyI6W10sIm1hcHBpbmdzIjoiQUFBQTtFQUNFLGFBQUE7RUFDQSxtQkFBQTtFQUNBLFFBQUE7QUFDRjtBQUNFO0VBQ0UsY0FBQTtBQUNKOztBQUdBO0VBQ0UsZ0JBQUE7QUFBRjs7QUFHQTtFQUNFLGtCQUFBO0VBQ0EsWUFBQTtFQUNBLGVBQUE7QUFBRjs7QUFHQTtFQUNFLGNBQUE7RUFDQSxlQUFBO0VBQ0EsZ0JBQUE7RUFDQSxrQkFBQTtBQUFGOztBQUdBO0VBQ0UsV0FBQTtBQUFGOztBQUdBO0VBQ0UsYUFBQTtFQUNBLG1CQUFBO0VBQ0EsUUFBQTtFQUNBLGVBQUE7RUFDQSxzQkFBQTtBQUFGO0FBRUU7RUFDRSxlQUFBO0VBQ0EsV0FBQTtFQUNBLFlBQUE7QUFBSjtBQUdFO0VBQ0UsY0FBQTtBQURKO0FBSUU7RUFDRSxjQUFBO0FBRko7O0FBTUE7RUFDRSxhQUFBO0VBQ0EsdUJBQUE7RUFDQSxRQUFBO0VBQ0EsbUNBQUE7RUFDQSx3Q0FBQTtFQUNBLGtCQUFBO0VBQ0Esa0JBQUE7RUFDQSxlQUFBO0VBQ0EsY0FBQTtFQUNBLGVBQUE7RUFDQSxzQkFBQTtBQUhGO0FBS0U7RUFDRSxjQUFBO0VBQ0EsZUFBQTtFQUNBLFdBQUE7RUFDQSxZQUFBO0FBSEo7O0FBT0E7RUFDRSxhQUFBO0VBQ0EsbUJBQUE7RUFDQSxTQUFBO0VBQ0EsZ0JBQUE7RUFDQSxlQUFBO0VBQ0EsWUFBQTtBQUpGIiwic291cmNlc0NvbnRlbnQiOlsiLmRpYWxvZy10aXRsZSB7XG4gIGRpc3BsYXk6IGZsZXg7XG4gIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gIGdhcDogOHB4O1xuXG4gIG1hdC1pY29uIHtcbiAgICBjb2xvcjogIzE5NzZkMjtcbiAgfVxufVxuXG4uZGlhbG9nLWNvbnRlbnQge1xuICBtaW4td2lkdGg6IDQ4MHB4O1xufVxuXG4uZGlhbG9nLWRlc2NyaXB0aW9uIHtcbiAgbWFyZ2luOiAwIDAgMTZweCAwO1xuICBvcGFjaXR5OiAwLjc7XG4gIGZvbnQtc2l6ZTogMTNweDtcbn1cblxuLmZpZWxkLWxhYmVsIHtcbiAgZGlzcGxheTogYmxvY2s7XG4gIGZvbnQtc2l6ZTogMTNweDtcbiAgZm9udC13ZWlnaHQ6IDUwMDtcbiAgbWFyZ2luLWJvdHRvbTogNHB4O1xufVxuXG4uZnVsbC13aWR0aCB7XG4gIHdpZHRoOiAxMDAlO1xufVxuXG4udmFsaWRhdGlvbi1tZXNzYWdlIHtcbiAgZGlzcGxheTogZmxleDtcbiAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAgZ2FwOiA2cHg7XG4gIGZvbnQtc2l6ZTogMTNweDtcbiAgbWFyZ2luOiAtMTJweCAwIDEycHggMDtcblxuICBtYXQtaWNvbiB7XG4gICAgZm9udC1zaXplOiAxOHB4O1xuICAgIHdpZHRoOiAxOHB4O1xuICAgIGhlaWdodDogMThweDtcbiAgfVxuXG4gICYudmFsaWRhdGlvbi1vayB7XG4gICAgY29sb3I6ICMyZTdkMzI7XG4gIH1cblxuICAmLnZhbGlkYXRpb24tZmFpbCB7XG4gICAgY29sb3I6ICNlZjZjMDA7XG4gIH1cbn1cblxuLmVycm9yLWJveCB7XG4gIGRpc3BsYXk6IGZsZXg7XG4gIGFsaWduLWl0ZW1zOiBmbGV4LXN0YXJ0O1xuICBnYXA6IDhweDtcbiAgYmFja2dyb3VuZDogcmdiYSgyNDQsIDY3LCA1NCwgMC4wOCk7XG4gIGJvcmRlcjogMXB4IHNvbGlkIHJnYmEoMjQ0LCA2NywgNTQsIDAuNCk7XG4gIGJvcmRlci1yYWRpdXM6IDRweDtcbiAgcGFkZGluZzogMTBweCAxMnB4O1xuICBtYXJnaW4tdG9wOiA4cHg7XG4gIGNvbG9yOiAjYzYyODI4O1xuICBmb250LXNpemU6IDEzcHg7XG4gIHdvcmQtYnJlYWs6IGJyZWFrLXdvcmQ7XG5cbiAgbWF0LWljb24ge1xuICAgIGZsZXgtc2hyaW5rOiAwO1xuICAgIGZvbnQtc2l6ZTogMjBweDtcbiAgICB3aWR0aDogMjBweDtcbiAgICBoZWlnaHQ6IDIwcHg7XG4gIH1cbn1cblxuLnByb2dyZXNzLWJveCB7XG4gIGRpc3BsYXk6IGZsZXg7XG4gIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gIGdhcDogMTJweDtcbiAgbWFyZ2luLXRvcDogMTJweDtcbiAgZm9udC1zaXplOiAxM3B4O1xuICBvcGFjaXR5OiAwLjg7XG59XG4iXSwic291cmNlUm9vdCI6IiJ9 */"]
    });
  }
}

/***/ }),

/***/ 6235:
/*!******************************************************************************!*\
  !*** ./src/app/git/dialogs/git-branch-dialog/git-branch-dialog.component.ts ***!
  \******************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "GitBranchDialogComponent": () => (/* binding */ GitBranchDialogComponent)
/* harmony export */ });
/* harmony import */ var _home_carlo_Documents_sviluppo_MdExplorer_MdExplorer_client2_node_modules_babel_runtime_helpers_esm_asyncToGenerator_js__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ./node_modules/@babel/runtime/helpers/esm/asyncToGenerator.js */ 1670);
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _new_branch_dialog_new_branch_dialog_component__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! ../new-branch-dialog/new-branch-dialog.component */ 7515);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _services_gitservice_service__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! ../../services/gitservice.service */ 7224);
/* harmony import */ var _angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! @angular/material/legacy-snack-bar */ 7402);
/* harmony import */ var _signalR_services_server_messages_service__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! ../../../signalR/services/server-messages.service */ 8635);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! @ngx-translate/core */ 8699);
/* harmony import */ var _md_explorer_services_agent_workspace_service__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! ../../../md-explorer/services/agent-workspace.service */ 242);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_10__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_legacy_card__WEBPACK_IMPORTED_MODULE_11__ = __webpack_require__(/*! @angular/material/legacy-card */ 7315);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_12__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_13__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_14__ = __webpack_require__(/*! @angular/material/legacy-progress-spinner */ 7578);
/* harmony import */ var _angular_forms__WEBPACK_IMPORTED_MODULE_15__ = __webpack_require__(/*! @angular/forms */ 2508);
/* harmony import */ var _components_git_repo_picker_git_repo_picker_component__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! ../../components/git-repo-picker/git-repo-picker.component */ 346);

















function GitBranchDialogComponent_div_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 16)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](2, "info");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r0 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](5, 1, ctx_r0.onRoot ? "GITFLOW.ROOT_SWITCH_NOTE" : "GITFLOW.CHILD_SWITCH_NOTE"));
  }
}
function GitBranchDialogComponent_div_8_li_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const f_r10 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](f_r10);
  }
}
const _c0 = function (a0, a1) {
  return {
    branch: a0,
    count: a1
  };
};
function GitBranchDialogComponent_div_8_Template(rf, ctx) {
  if (rf & 1) {
    const _r12 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 17)(1, "p")(2, "mat-icon", 18);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](3, "info");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](6, "ul", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](7, GitBranchDialogComponent_div_8_li_7_Template, 2, 1, "li", 20);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](8, "p", 21);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](9);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](10, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](11, "div", 22)(12, "button", 23);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("click", function GitBranchDialogComponent_div_8_Template_button_click_12_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵrestoreView"](_r12);
      const ctx_r11 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵresetView"](ctx_r11.cancelSwitch());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](13);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](14, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](15, "button", 24);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("click", function GitBranchDialogComponent_div_8_Template_button_click_15_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵrestoreView"](_r12);
      const ctx_r13 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵresetView"](ctx_r13.confirmSwitch());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](16);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](17, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()()();
  }
  if (rf & 2) {
    const ctx_r1 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind2"](5, 5, "GIT_BRANCH.CARRY_CONFIRM", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpureFunction2"](14, _c0, ctx_r1.pendingSwitch.branch.name, ctx_r1.pendingSwitch.files.length)), "");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngForOf", ctx_r1.pendingSwitch.files);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](10, 8, "GIT_BRANCH.CARRY_NOTE"));
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](14, 10, "COMMON.CANCEL"));
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](17, 12, "GIT_BRANCH.CARRY_GO"));
  }
}
function GitBranchDialogComponent_div_9_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 25)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](2, "block");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r2 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](ctx_r2.switchRefusal);
  }
}
function GitBranchDialogComponent_div_10_span_8_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 30);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r14 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate2"](" ", ctx_r14.currentBranch.howManyFilesAreChanged, " ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 2, "GIT_BRANCH.FILES_MODIFIED"), "");
  }
}
function GitBranchDialogComponent_div_10_span_9_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 30);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r15 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate2"](" ", ctx_r15.currentBranch.howManyCommitAreToPush, " ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 2, "GIT_BRANCH.COMMITS_TO_PUSH"), "");
  }
}
function GitBranchDialogComponent_div_10_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 26)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](2, "check_circle");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](3, "span", 27);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](6, "span", 28);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](7);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](8, GitBranchDialogComponent_div_10_span_8_Template, 3, 4, "span", 29);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](9, GitBranchDialogComponent_div_10_span_9_Template, 3, 4, "span", 29);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r3 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](5, 4, "GIT_BRANCH.CURRENT_BRANCH"));
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](ctx_r3.currentBranch.name);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx_r3.currentBranch.somethingIsChangedInTheBranch);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx_r3.currentBranch.howManyCommitAreToPush > 0);
  }
}
const _c1 = function (a0, a1) {
  return {
    shown: a0,
    total: a1
  };
};
function GitBranchDialogComponent_div_11_Template(rf, ctx) {
  if (rf & 1) {
    const _r17 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 31)(1, "label", 32);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](4, "div", 33)(5, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](6, "search");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](7, "input", 34);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("ngModelChange", function GitBranchDialogComponent_div_11_Template_input_ngModelChange_7_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵrestoreView"](_r17);
      const ctx_r16 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵresetView"](ctx_r16.searchTerm = $event);
    })("ngModelChange", function GitBranchDialogComponent_div_11_Template_input_ngModelChange_7_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵrestoreView"](_r17);
      const ctx_r18 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵresetView"](ctx_r18.filterBranches());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](8, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](9, "span", 35);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](10);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](11, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()()();
  }
  if (rf & 2) {
    const ctx_r4 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](3, 4, "GIT_BRANCH.SEARCH_BRANCH"));
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngModel", ctx_r4.searchTerm)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](8, 6, "GIT_BRANCH.SEARCH_PLACEHOLDER"));
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind2"](11, 8, "GIT_BRANCH.SHOWN", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpureFunction2"](11, _c1, ctx_r4.shownCount, ctx_r4.rows.length)));
  }
}
function GitBranchDialogComponent_div_12_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 36);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelement"](1, "mat-spinner", 37);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](2, "p");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](4, 1, "GIT_BRANCH.LOADING_BRANCHES"));
  }
}
function GitBranchDialogComponent_mat_card_13_Template(rf, ctx) {
  if (rf & 1) {
    const _r20 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "mat-card", 38)(1, "mat-card-content")(2, "mat-icon", 39);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](3, "error");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](4, "p");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](6, "button", 40);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("click", function GitBranchDialogComponent_mat_card_13_Template_button_click_6_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵrestoreView"](_r20);
      const ctx_r19 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵresetView"](ctx_r19.loadBranches());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](7, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](8, "refresh");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](9);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](10, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()()();
  }
  if (rf & 2) {
    const ctx_r6 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](ctx_r6.error);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](10, 2, "GIT_BRANCH.RETRY"), " ");
  }
}
function GitBranchDialogComponent_div_14_section_1_p_11_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "p", 52);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 1, "GIT_BRANCH.INTERNAL_HINT"));
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 65);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 1, "GIT_BRANCH.CURRENT"));
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_8_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 66);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 1, "GIT_BRANCH.ON_COMPUTER"));
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_9_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 67);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const b_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵattribute"]("title", b_r27.openIn);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 2, "GIT_BRANCH.IN_ROUND_COPY"));
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_10_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 67);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const b_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵattribute"]("title", b_r27.openIn);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 2, "GIT_BRANCH.IN_OTHER_COPY"));
  }
}
const _c2 = function (a0) {
  return {
    remote: a0
  };
};
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_11_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 66);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const b_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind2"](2, 1, "GIT_BRANCH.ON_REMOTE", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpureFunction1"](4, _c2, b_r27.remote)));
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_12_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 30);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const b_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate2"]("\u2191 ", b_r27.ahead, " ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 2, "GIT_BRANCH.AHEAD"), "");
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_13_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 30);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const b_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate2"]("\u2193 ", b_r27.behind, " ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 2, "GIT_BRANCH.BEHIND"), "");
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_14_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 68);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "date");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const b_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind2"](2, 1, b_r27.date, "dd/MM/yyyy HH:mm"));
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_15_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "span", 69);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const b_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](b_r27.message);
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_button_16_Template(rf, ctx) {
  if (rf & 1) {
    const _r47 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "button", 70);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("click", function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_button_16_Template_button_click_0_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵrestoreView"](_r47);
      const b_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
      const ctx_r45 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](4);
      ctx_r45.switchToBranch(b_r27);
      return _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵresetView"]($event.stopPropagation());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const b_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
    const ctx_r37 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("disabled", ctx_r37.isSwitching);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 2, b_r27.roundId && ctx_r37.onRoot ? "GIT_BRANCH.ENTER_ROUND" : "GIT_BRANCH.SWITCH"), " ");
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_Template(rf, ctx) {
  if (rf & 1) {
    const _r50 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 54);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("click", function GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_Template_div_click_0_listener() {
      const restoredCtx = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵrestoreView"](_r50);
      const b_r27 = restoredCtx.$implicit;
      const ctx_r49 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](4);
      return _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵresetView"](ctx_r49.switchToBranch(b_r27));
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](1, "mat-icon", 55);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](3, "div", 56)(4, "div", 57);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](6, "div", 58);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](7, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_7_Template, 3, 3, "span", 59);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](8, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_8_Template, 3, 3, "span", 60);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](9, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_9_Template, 3, 4, "span", 61);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](10, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_10_Template, 3, 4, "span", 61);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](11, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_11_Template, 3, 6, "span", 60);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](12, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_12_Template, 3, 4, "span", 29);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](13, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_13_Template, 3, 4, "span", 29);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](14, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_14_Template, 3, 4, "span", 62);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](15, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_span_15_Template, 2, 1, "span", 63);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](16, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_button_16_Template, 3, 4, "button", 64);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const b_r27 = ctx.$implicit;
    const ctx_r26 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵclassProp"]("bl-row--current", b_r27.current)("bl-row--internal", b_r27.internal)("bl-row--busy", ctx_r26.isSwitching);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵattribute"]("title", b_r27.name);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](b_r27.current ? "check_circle" : b_r27.local ? "computer" : "cloud");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](b_r27.name);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", b_r27.current);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", b_r27.local);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", b_r27.roundId);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", b_r27.openIn && !b_r27.roundId);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", b_r27.remote);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", b_r27.ahead);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", b_r27.behind);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", b_r27.date);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", b_r27.message);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", !b_r27.current && !b_r27.internal);
  }
}
function GitBranchDialogComponent_div_14_section_1_ng_container_12_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](1, GitBranchDialogComponent_div_14_section_1_ng_container_12_div_1_Template, 17, 19, "div", 53);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const section_r23 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]().$implicit;
    const ctx_r25 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngForOf", section_r23.rows)("ngForTrackBy", ctx_r25.trackByName);
  }
}
function GitBranchDialogComponent_div_14_section_1_Template(rf, ctx) {
  if (rf & 1) {
    const _r53 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "section", 44)(1, "button", 45);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("click", function GitBranchDialogComponent_div_14_section_1_Template_button_click_1_listener() {
      const restoredCtx = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵrestoreView"](_r53);
      const section_r23 = restoredCtx.$implicit;
      const ctx_r52 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](2);
      return _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵresetView"](ctx_r52.toggle(section_r23));
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](2, "mat-icon", 46);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](4, "mat-icon", 47);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](6, "span", 48);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](7);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](8, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](9, "span", 49);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](10);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](11, GitBranchDialogComponent_div_14_section_1_p_11_Template, 3, 3, "p", 50);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](12, GitBranchDialogComponent_div_14_section_1_ng_container_12_Template, 2, 2, "ng-container", 51);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const section_r23 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵattribute"]("aria-expanded", section_r23.open);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](section_r23.open ? "expand_more" : "chevron_right");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](section_r23.icon);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](8, 7, "GIT_BRANCH.SECTION_" + section_r23.key.toUpperCase()));
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](section_r23.rows.length);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", section_r23.open && section_r23.key === "internal");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", section_r23.open);
  }
}
function GitBranchDialogComponent_div_14_div_2_button_6_Template(rf, ctx) {
  if (rf & 1) {
    const _r56 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "button", 23);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("click", function GitBranchDialogComponent_div_14_div_2_button_6_Template_button_click_0_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵrestoreView"](_r56);
      const ctx_r55 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](3);
      ctx_r55.searchTerm = "";
      return _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵresetView"](ctx_r55.filterBranches());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](2, 1, "GIT_BRANCH.CLEAR_SEARCH"), " ");
  }
}
function GitBranchDialogComponent_div_14_div_2_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 71)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](2, "search_off");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](3, "p");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](6, GitBranchDialogComponent_div_14_div_2_button_6_Template, 3, 3, "button", 72);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r22 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](5, 2, "GIT_BRANCH.NO_BRANCHES_FOUND"));
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx_r22.searchTerm);
  }
}
function GitBranchDialogComponent_div_14_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 41);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](1, GitBranchDialogComponent_div_14_section_1_Template, 13, 9, "section", 42);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](2, GitBranchDialogComponent_div_14_div_2_Template, 7, 4, "div", 43);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r7 = _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngForOf", ctx_r7.sections);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx_r7.sections.length === 0);
  }
}
function GitBranchDialogComponent_div_15_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "div", 73);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelement"](1, "mat-spinner", 74);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](2, "p");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](4, 1, "GIT_BRANCH.SWITCHING"));
  }
}
class GitBranchDialogComponent {
  constructor(dialogRef, data, gitService, snackBar, dialog, serverMessages, translate, agentWorkspace) {
    this.dialogRef = dialogRef;
    this.data = data;
    this.gitService = gitService;
    this.snackBar = snackBar;
    this.dialog = dialog;
    this.serverMessages = serverMessages;
    this.translate = translate;
    this.agentWorkspace = agentWorkspace;
    this.currentBranch = null;
    /** Tutti i rami, uno per nome. */
    this.rows = [];
    this.sections = [];
    /** Le sezioni chiuse dalla persona (le altre aperte); quella dei rami interni parte chiusa. */
    this.closed = new Set(['internal']);
    this.searchTerm = '';
    this.isLoading = true;
    this.isSwitching = false;
    this.error = null;
    /** I repository fra cui scegliere, e quello di cui si stanno guardando i rami. */
    this.repos = [];
    this.activeRepo = null;
    /** Vero se un ramo è stato cambiato: chi ha aperto il dialogo deve rileggere lo stato. */
    this.switched = false;
    /** Perché l'ultimo cambio di ramo è stato rifiutato: dice cosa fare prima. */
    this.switchRefusal = null;
    /** Il cambio di ramo in attesa di conferma, con i file non registrati che vengono con te. */
    this.pendingSwitch = null;
  }
  ngOnInit() {
    this.repos = this.data.repos || [];
    this.activeRepo = this.repos.find(r => r.isRoot) || this.repos[0] || null;
    this.loadBranchInfo();
    this.loadBranches();
  }
  /** Il percorso su cui si agisce: il repository scelto, o il progetto se non c'è scelta. */
  get activePath() {
    return this.activeRepo?.path || this.data.projectPath;
  }
  /** Si stanno guardando i rami del progetto, non di un submodule. */
  get onRoot() {
    return !this.activeRepo || this.activeRepo.isRoot;
  }
  selectRepo(repo) {
    this.activeRepo = repo;
    this.searchTerm = '';
    this.currentBranch = null;
    this.loadBranchInfo();
    this.loadBranches();
  }
  loadBranchInfo() {
    const path = this.activePath;
    this.gitService.modernGetBranchStatus(path).subscribe({
      next: branch => {
        if (path !== this.activePath) return; // nel frattempo si è scelto un altro repository
        this.currentBranch = branch;
        // Il ramo mostrato nella toolbar è quello del PROGETTO: lo stato di un submodule non
        // deve finirci dentro, altrimenti la toolbar mostrerebbe il ramo del submodule.
        if (this.onRoot) this.gitService.currentBranch$.next(branch);
      },
      error: err => {
        this.error = this.translate.instant('GIT_BRANCH.LOAD_INFO_ERROR');
        console.error('Error loading branch info:', err);
      }
    });
  }
  loadBranches() {
    this.isLoading = true;
    this.error = null;
    this.gitService.getBranches(this.activePath, true).subscribe({
      next: branches => {
        this.rows = GitBranchDialogComponent.merge(branches || []);
        this.filterBranches();
        this.isLoading = false;
      },
      error: err => {
        this.isLoading = false;
        this.error = this.translate.instant('GIT_BRANCH.LOAD_LIST_ERROR');
        console.error('Error loading branches:', err);
      }
    });
  }
  /** Un ramo per nome: quello sul computer e quello su origin sono la stessa riga. */
  static merge(branches) {
    const byName = new Map();
    const row = name => {
      if (!byName.has(name)) {
        byName.set(name, {
          name,
          current: false,
          local: false,
          ahead: 0,
          behind: 0,
          internal: name === 'mde' || name.startsWith('mde/')
        });
      }
      return byName.get(name);
    };
    for (const b of branches) {
      if (b.isRemote) {
        const slash = b.name.indexOf('/');
        if (slash < 0) continue;
        const short = b.name.substring(slash + 1);
        if (short === 'HEAD') continue;
        const r = row(short);
        r.remote = b.name.substring(0, slash);
        if (!r.local) GitBranchDialogComponent.lastCommit(r, b);
      } else {
        const r = row(b.name);
        r.local = true;
        r.current = !!b.isCurrent;
        r.ahead = b.commitsAhead || 0;
        r.behind = b.commitsBehind || 0;
        r.openIn = b.openIn || undefined;
        r.roundId = b.roundId || undefined;
        GitBranchDialogComponent.lastCommit(r, b);
      }
    }
    return [...byName.values()];
  }
  static lastCommit(r, b) {
    const d = b.lastCommitDate ? new Date(b.lastCommitDate) : undefined;
    r.date = d && !isNaN(d.getTime()) && d.getFullYear() > 1 ? d : undefined;
    r.message = b.lastCommitMessage || undefined;
  }
  static sectionOf(r) {
    if (r.internal) return 'internal';
    if (r.name.startsWith('agent/')) return 'agents';
    if (r.name.startsWith('workflow/')) return 'rounds';
    return 'work';
  }
  /** Le sezioni con i rami che rispondono alla ricerca: in cima il ramo corrente, poi i più recenti. */
  filterBranches() {
    const q = this.searchTerm.trim().toLowerCase();
    const icons = {
      work: 'call_split',
      rounds: 'route',
      agents: 'smart_toy',
      internal: 'settings'
    };
    const keys = ['work', 'rounds', 'agents', 'internal'];
    this.sections = keys.map(key => ({
      key,
      icon: icons[key],
      open: !!q || !this.closed.has(key),
      rows: this.rows.filter(r => GitBranchDialogComponent.sectionOf(r) === key && (!q || r.name.toLowerCase().includes(q))).sort((a, b) => +b.current - +a.current || (b.date?.getTime() || 0) - (a.date?.getTime() || 0) || a.name.localeCompare(b.name))
    })).filter(s => s.rows.length > 0);
  }
  get shownCount() {
    return this.sections.reduce((n, s) => n + s.rows.length, 0);
  }
  toggle(section) {
    section.open = !section.open;
    if (section.open) this.closed.delete(section.key);else this.closed.add(section.key);
  }
  trackByName(_, r) {
    return r.name;
  }
  switchToBranch(branch) {
    var _this = this;
    return (0,_home_carlo_Documents_sviluppo_MdExplorer_MdExplorer_client2_node_modules_babel_runtime_helpers_esm_asyncToGenerator_js__WEBPACK_IMPORTED_MODULE_0__["default"])(function* () {
      if (branch.internal) return;
      if (branch.current) {
        _this.snackBar.open(_this.translate.instant('GIT_BRANCH.ALREADY_ON_BRANCH'), 'OK', {
          duration: 2000
        });
        return;
      }
      if (_this.isSwitching) {
        return; // Prevent multiple simultaneous switches
      }
      // Il ramo di un giro sta nella copia del giro: ci si entra come con «Entra nel giro», e la cartella del progetto resta sul
      // suo ramo. Un ramo aperto in un'altra copia non si apre qui: git non lo apre in due cartelle.
      if (branch.roundId && _this.onRoot) {
        _this.isSwitching = true;
        _this.agentWorkspace.enterRound(branch.roundId).subscribe({
          next: () => {
            _this.isSwitching = false;
            _this.dialogRef.close(true);
          },
          error: err => {
            _this.isSwitching = false;
            _this.switchRefusal = err?.error?.error || err?.error || err?.message || String(err);
          }
        });
        return;
      }
      if (branch.openIn) {
        _this.switchRefusal = _this.translate.instant('GIT_BRANCH.OPEN_IN_COPY', {
          branch: branch.name,
          path: branch.openIn
        });
        return;
      }
      // Il lavoro aperto: lo si elenca e si chiede conferma qui dentro (prima era un confirm() del browser con un testo
      // che parlava di «perdere le modifiche», e un force che non arrivava mai al servizio). Se non si sa com'è la cartella,
      // non si cambia ramo alla cieca: lo si dice.
      _this.gitService.newBranchPreview(_this.activePath).subscribe({
        next: preview => {
          if (preview.carriedFiles.length > 0) {
            _this.pendingSwitch = {
              branch,
              files: preview.carriedFiles
            };
          } else {
            _this.performCheckout(branch);
          }
        },
        error: err => {
          _this.switchRefusal = _this.translate.instant('GIT_BRANCH.STATUS_UNKNOWN') + ' ' + (err?.error?.error || err?.message || err);
        }
      });
    })();
  }
  confirmSwitch() {
    const pending = this.pendingSwitch;
    this.pendingSwitch = null;
    if (pending) this.performCheckout(pending.branch);
  }
  cancelSwitch() {
    this.pendingSwitch = null;
  }
  /** «Nuovo ramo» anche da qui: nasce nel repository che si sta guardando. */
  openNewBranch() {
    this.dialog.open(_new_branch_dialog_new_branch_dialog_component__WEBPACK_IMPORTED_MODULE_1__.NewBranchDialogComponent, {
      width: '620px',
      data: {
        projectName: this.data.projectName,
        repos: this.activeRepo ? [this.activeRepo] : this.repos
      }
    }).afterClosed().subscribe(created => {
      if (!created) return;
      this.switched = true;
      this.loadBranchInfo();
      this.loadBranches();
    });
  }
  performCheckout(branch) {
    this.isSwitching = true;
    this.error = null;
    this.switchRefusal = null;
    // Il nome senza «origin/»: se il ramo è solo su origin, il servizio crea quello sul computer che lo segue.
    const branchName = branch.name;
    const path = this.activePath;
    const onRoot = this.onRoot;
    this.gitService.checkoutBranch(path, branchName, this.serverMessages.connectionId).subscribe({
      next: result => {
        this.isSwitching = false;
        if (result.success) {
          const actualBranchName = result.branchName || branchName;
          this.switched = true;
          if (this.activeRepo) {
            this.activeRepo.branch = actualBranchName;
            this.activeRepo.detached = false;
          }
          // Con un avviso da leggere il messaggio resta finché non lo si chiude: dice quale
          // submodule NON è stato portato alla versione del ramo nuovo, e perché.
          const warnings = result.warnings || [];
          this.snackBar.open([this.translate.instant('GIT_BRANCH.SWITCHED_TO', {
            branch: actualBranchName
          }), ...warnings].join(' '), 'OK', {
            duration: warnings.length ? undefined : 3000,
            panelClass: ['success-snackbar']
          });
          // Il ramo della toolbar è quello del progetto: si aggiorna solo se è lui ad aver cambiato ramo.
          if (result.branchName && onRoot) {
            this.gitService.currentBranch$.next({
              id: '',
              name: result.branchName,
              somethingIsChangedInTheBranch: false,
              howManyFilesAreChanged: 0,
              howManyCommitAreToPush: 0,
              fullPath: this.data.projectPath
            });
          }
          // Refresh branch list
          this.loadBranchInfo();
          this.loadBranches();
          this.reloadRepos();
        } else {
          // Un rifiuto dice cosa fare prima (per esempio: un submodule ha lavoro non salvato):
          // resta scritto nel dialogo, senza sparire dopo qualche secondo. Non è un errore di
          // caricamento, quindi l'elenco dei rami resta dov'è.
          this.switchRefusal = result.error || this.translate.instant('GIT_BRANCH.SWITCH_ERROR');
        }
      },
      error: err => {
        this.isSwitching = false;
        this.error = this.translate.instant('GIT_BRANCH.NETWORK_ERROR');
        console.error('Checkout error:', err);
        this.snackBar.open(this.error, 'OK', {
          duration: 5000,
          panelClass: ['error-snackbar']
        });
      }
    });
  }
  /**
   * Dopo un cambio di ramo il selettore diceva ancora il ramo di prima — e, cambiando ramo al
   * progetto, anche quello dei submodule, che nel frattempo si erano spostati.
   */
  reloadRepos() {
    if (!this.data.reloadRepos) return;
    const activePath = this.activePath;
    this.data.reloadRepos().subscribe({
      next: repos => {
        if (!repos.length) return;
        this.repos = repos;
        this.activeRepo = repos.find(r => r.path === activePath) || repos.find(r => r.isRoot) || repos[0];
      },
      error: err => console.error('Error reloading repositories:', err)
    });
  }
  onClose() {
    this.dialogRef.close(this.switched);
  }
  static {
    this.ɵfac = function GitBranchDialogComponent_Factory(t) {
      return new (t || GitBranchDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_7__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_7__.MAT_LEGACY_DIALOG_DATA), _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵdirectiveInject"](_services_gitservice_service__WEBPACK_IMPORTED_MODULE_2__.GITService), _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵdirectiveInject"](_angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_8__.MatLegacySnackBar), _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_7__.MatLegacyDialog), _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵdirectiveInject"](_signalR_services_server_messages_service__WEBPACK_IMPORTED_MODULE_3__.MdServerMessagesService), _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵdirectiveInject"](_ngx_translate_core__WEBPACK_IMPORTED_MODULE_9__.TranslateService), _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵdirectiveInject"](_md_explorer_services_agent_workspace_service__WEBPACK_IMPORTED_MODULE_4__.AgentWorkspaceService));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵdefineComponent"]({
      type: GitBranchDialogComponent,
      selectors: [["app-git-branch-dialog"]],
      decls: 27,
      vars: 24,
      consts: [["mat-dialog-title", ""], [1, "dialog-icon"], [1, "branch-dialog-content"], [3, "repos", "selected", "disabled", "selectedChange"], ["class", "switch-note", 4, "ngIf"], ["class", "switch-confirm", 4, "ngIf"], ["class", "switch-refusal", 4, "ngIf"], ["class", "bl-current", 4, "ngIf"], ["class", "bl-search", 4, "ngIf"], ["class", "loading-container", 4, "ngIf"], ["class", "error-card", 4, "ngIf"], ["class", "bl-list", 4, "ngIf"], ["class", "switching-overlay", 4, "ngIf"], ["align", "end"], ["mat-stroked-button", "", 3, "disabled", "click"], ["mat-button", "", 3, "disabled", "click"], [1, "switch-note"], [1, "switch-confirm"], ["inline", ""], [1, "switch-confirm-files"], [4, "ngFor", "ngForOf"], [1, "switch-confirm-note"], [1, "switch-confirm-actions"], ["mat-button", "", 3, "click"], ["mat-flat-button", "", "color", "primary", 3, "click"], [1, "switch-refusal"], [1, "bl-current"], [1, "bl-current-label"], [1, "bl-current-name"], ["class", "bl-tag bl-tag--warn", 4, "ngIf"], [1, "bl-tag", "bl-tag--warn"], [1, "bl-search"], ["for", "bl-search"], [1, "bl-search-box"], ["id", "bl-search", "type", "search", "autocomplete", "off", "spellcheck", "false", 3, "ngModel", "placeholder", "ngModelChange"], [1, "bl-count"], [1, "loading-container"], ["diameter", "50"], [1, "error-card"], ["color", "warn"], ["mat-raised-button", "", "color", "primary", 3, "click"], [1, "bl-list"], ["class", "bl-section", 4, "ngFor", "ngForOf"], ["class", "empty-state", 4, "ngIf"], [1, "bl-section"], ["type", "button", 1, "bl-section-head", 3, "click"], [1, "bl-chevron"], [1, "bl-section-icon"], [1, "bl-section-title"], [1, "bl-section-count"], ["class", "bl-section-hint", 4, "ngIf"], [4, "ngIf"], [1, "bl-section-hint"], ["class", "bl-row", 3, "bl-row--current", "bl-row--internal", "bl-row--busy", "click", 4, "ngFor", "ngForOf", "ngForTrackBy"], [1, "bl-row", 3, "click"], [1, "bl-icon"], [1, "bl-main"], [1, "bl-name"], [1, "bl-meta"], ["class", "bl-tag bl-tag--current", 4, "ngIf"], ["class", "bl-tag", 4, "ngIf"], ["class", "bl-tag bl-tag--copy", 4, "ngIf"], ["class", "bl-date", 4, "ngIf"], ["class", "bl-message", 4, "ngIf"], ["mat-stroked-button", "", "class", "bl-go", 3, "disabled", "click", 4, "ngIf"], [1, "bl-tag", "bl-tag--current"], [1, "bl-tag"], [1, "bl-tag", "bl-tag--copy"], [1, "bl-date"], [1, "bl-message"], ["mat-stroked-button", "", 1, "bl-go", 3, "disabled", "click"], [1, "empty-state"], ["mat-button", "", 3, "click", 4, "ngIf"], [1, "switching-overlay"], ["diameter", "40"]],
      template: function GitBranchDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](0, "h2", 0)(1, "mat-icon", 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](2, "account_tree");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](4, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](5, "mat-dialog-content", 2)(6, "app-git-repo-picker", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("selectedChange", function GitBranchDialogComponent_Template_app_git_repo_picker_selectedChange_6_listener($event) {
            return ctx.selectRepo($event);
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](7, GitBranchDialogComponent_div_7_Template, 6, 3, "div", 4);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](8, GitBranchDialogComponent_div_8_Template, 18, 17, "div", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](9, GitBranchDialogComponent_div_9_Template, 5, 1, "div", 6);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](10, GitBranchDialogComponent_div_10_Template, 10, 6, "div", 7);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](11, GitBranchDialogComponent_div_11_Template, 12, 14, "div", 8);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](12, GitBranchDialogComponent_div_12_Template, 5, 3, "div", 9);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](13, GitBranchDialogComponent_mat_card_13_Template, 11, 4, "mat-card", 10);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](14, GitBranchDialogComponent_div_14_Template, 3, 2, "div", 11);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtemplate"](15, GitBranchDialogComponent_div_15_Template, 5, 3, "div", 12);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](16, "mat-dialog-actions", 13)(17, "button", 14);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("click", function GitBranchDialogComponent_Template_button_click_17_listener() {
            return ctx.openNewBranch();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](18, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](19, "add");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](20);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](21, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](22, "button", 15);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵlistener"]("click", function GitBranchDialogComponent_Template_button_click_22_listener() {
            return ctx.onClose();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementStart"](23, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](24, "close");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtext"](25);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipe"](26, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵelementEnd"]()();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate2"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](4, 18, "GIT_BRANCH.TITLE"), " ", ctx.data.projectName ? "- " + ctx.data.projectName : "", "\n");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("repos", ctx.repos)("selected", ctx.activeRepo)("disabled", ctx.isLoading || ctx.isSwitching);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx.repos.length > 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx.pendingSwitch);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx.switchRefusal);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx.currentBranch && !ctx.isLoading);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", !ctx.isLoading);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx.isLoading);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx.error && !ctx.isLoading);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", !ctx.isLoading && !ctx.error);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("ngIf", ctx.isSwitching);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("disabled", ctx.isSwitching || ctx.isLoading);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](21, 20, "NEW_BRANCH.MENU"), " ");
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵproperty"]("disabled", ctx.isSwitching);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_6__["ɵɵpipeBind1"](26, 22, "COMMON.CLOSE"), " ");
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_10__.NgForOf, _angular_common__WEBPACK_IMPORTED_MODULE_10__.NgIf, _angular_material_legacy_card__WEBPACK_IMPORTED_MODULE_11__.MatLegacyCard, _angular_material_legacy_card__WEBPACK_IMPORTED_MODULE_11__.MatLegacyCardContent, _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_12__.MatLegacyButton, _angular_material_icon__WEBPACK_IMPORTED_MODULE_13__.MatIcon, _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_14__.MatLegacyProgressSpinner, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_7__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_7__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_7__.MatLegacyDialogActions, _angular_forms__WEBPACK_IMPORTED_MODULE_15__.DefaultValueAccessor, _angular_forms__WEBPACK_IMPORTED_MODULE_15__.NgControlStatus, _angular_forms__WEBPACK_IMPORTED_MODULE_15__.NgModel, _components_git_repo_picker_git_repo_picker_component__WEBPACK_IMPORTED_MODULE_5__.GitRepoPickerComponent, _angular_common__WEBPACK_IMPORTED_MODULE_10__.DatePipe, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_9__.TranslatePipe],
      styles: ["h2.mat-dialog-title[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 12px;\n  margin: 0;\n  padding: 16px 24px;\n  border-bottom: 1px solid var(--mde-border-color);\n}\nh2.mat-dialog-title[_ngcontent-%COMP%]   .dialog-icon[_ngcontent-%COMP%] {\n  font-size: 28px;\n  height: 28px;\n  width: 28px;\n}\n\n.branch-dialog-content[_ngcontent-%COMP%] {\n  padding: 0 !important;\n  min-width: 600px;\n  min-height: 400px;\n  max-height: 70vh;\n  display: flex;\n  flex-direction: column;\n  position: relative;\n}\n\n.current-branch-card[_ngcontent-%COMP%] {\n  margin: 16px 24px;\n  background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);\n  color: white;\n}\n.current-branch-card[_ngcontent-%COMP%]   .mat-card-content[_ngcontent-%COMP%] {\n  padding: 16px;\n}\n.current-branch-card[_ngcontent-%COMP%]   .current-branch-header[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 12px;\n  margin-bottom: 12px;\n}\n.current-branch-card[_ngcontent-%COMP%]   .current-branch-header[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 32px;\n  height: 32px;\n  width: 32px;\n}\n.current-branch-card[_ngcontent-%COMP%]   .current-branch-header[_ngcontent-%COMP%]   .branch-details[_ngcontent-%COMP%] {\n  display: flex;\n  flex-direction: column;\n  gap: 4px;\n}\n.current-branch-card[_ngcontent-%COMP%]   .current-branch-header[_ngcontent-%COMP%]   .branch-details[_ngcontent-%COMP%]   .current-label[_ngcontent-%COMP%] {\n  font-size: 0.85em;\n  opacity: 0.9;\n}\n.current-branch-card[_ngcontent-%COMP%]   .current-branch-header[_ngcontent-%COMP%]   .branch-details[_ngcontent-%COMP%]   .current-branch-name[_ngcontent-%COMP%] {\n  font-size: 1.3em;\n  font-weight: 600;\n  font-family: \"Courier New\", monospace;\n}\n.current-branch-card[_ngcontent-%COMP%]   .branch-stats[_ngcontent-%COMP%]   mat-chip-list[_ngcontent-%COMP%] {\n  display: flex;\n  gap: 8px;\n}\n.current-branch-card[_ngcontent-%COMP%]   .branch-stats[_ngcontent-%COMP%]   mat-chip[_ngcontent-%COMP%] {\n  background-color: rgba(255, 255, 255, 0.2) !important;\n  color: white !important;\n}\n.current-branch-card[_ngcontent-%COMP%]   .branch-stats[_ngcontent-%COMP%]   mat-chip[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 18px;\n  height: 18px;\n  width: 18px;\n  margin-right: 4px;\n}\n\n.search-field[_ngcontent-%COMP%] {\n  margin: 16px 24px 0;\n  width: calc(100% - 48px);\n}\n.search-field[_ngcontent-%COMP%]   .mat-form-field-wrapper[_ngcontent-%COMP%] {\n  padding-bottom: 0;\n}\n\n.loading-container[_ngcontent-%COMP%] {\n  display: flex;\n  flex-direction: column;\n  align-items: center;\n  justify-content: center;\n  padding: 60px 40px;\n  gap: 16px;\n}\n.loading-container[_ngcontent-%COMP%]   p[_ngcontent-%COMP%] {\n  color: var(--mde-text-secondary);\n  font-size: 1.1em;\n}\n\n.error-card[_ngcontent-%COMP%] {\n  margin: 16px 24px;\n  border: 2px solid var(--mde-error-fg);\n}\n.error-card[_ngcontent-%COMP%]   .mat-card-content[_ngcontent-%COMP%] {\n  display: flex;\n  flex-direction: column;\n  align-items: center;\n  justify-content: center;\n  padding: 40px;\n  gap: 16px;\n}\n.error-card[_ngcontent-%COMP%]   .mat-card-content[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 48px;\n  height: 48px;\n  width: 48px;\n}\n.error-card[_ngcontent-%COMP%]   .mat-card-content[_ngcontent-%COMP%]   p[_ngcontent-%COMP%] {\n  color: var(--mde-error-fg);\n  font-size: 1.1em;\n  margin: 0;\n}\n\n.branch-list-container[_ngcontent-%COMP%] {\n  flex: 1;\n  overflow-y: auto;\n  margin: 0 24px 16px;\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-count[_ngcontent-%COMP%] {\n  padding: 8px 16px;\n  background-color: var(--mde-bg-tertiary);\n  border-radius: 4px 4px 0 0;\n  font-size: 0.9em;\n  color: var(--mde-text-secondary);\n  font-weight: 500;\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-tabs[_ngcontent-%COMP%] {\n  border: 1px solid var(--mde-border-color);\n  border-top: none;\n  border-radius: 0 0 4px 4px;\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-tabs[_ngcontent-%COMP%]     .mat-tab-header {\n  background-color: var(--mde-bg-tertiary);\n  border-bottom: 1px solid var(--mde-border-color);\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-tabs[_ngcontent-%COMP%]     .mat-tab-label {\n  min-width: 120px;\n  padding: 0 16px;\n  opacity: 0.8;\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-tabs[_ngcontent-%COMP%]     .mat-tab-label.mat-tab-label-active {\n  opacity: 1;\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-tabs[_ngcontent-%COMP%]     .mat-tab-body-wrapper {\n  max-height: calc(70vh - 300px);\n  overflow-y: auto;\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-tabs[_ngcontent-%COMP%]   .tab-icon[_ngcontent-%COMP%] {\n  margin-right: 8px;\n  font-size: 18px;\n  height: 18px;\n  width: 18px;\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-tabs[_ngcontent-%COMP%]   .tab-label[_ngcontent-%COMP%] {\n  font-weight: 500;\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-tabs[_ngcontent-%COMP%]   .tab-count[_ngcontent-%COMP%] {\n  margin-left: 4px;\n  font-size: 0.85em;\n  color: var(--mde-text-secondary);\n}\n.branch-list-container[_ngcontent-%COMP%]   .branch-list[_ngcontent-%COMP%] {\n  padding: 0;\n}\n\n.branch-item[_ngcontent-%COMP%] {\n  cursor: pointer;\n  transition: all 0.2s ease;\n  border-bottom: 1px solid var(--mde-border-color);\n  padding: 12px 16px !important;\n  height: auto !important;\n  min-height: 60px;\n}\n.branch-item[_ngcontent-%COMP%]:hover:not(.disabled) {\n  background-color: var(--mde-bg-hover);\n}\n.branch-item.current[_ngcontent-%COMP%] {\n  background-color: var(--mde-bg-selected);\n  border-left: 4px solid var(--mde-accent-primary);\n}\n.branch-item.current[_ngcontent-%COMP%]:hover {\n  background-color: var(--mde-bg-selected);\n}\n.branch-item.disabled[_ngcontent-%COMP%] {\n  opacity: 0.5;\n  cursor: not-allowed;\n}\n.branch-item[_ngcontent-%COMP%]:last-child {\n  border-bottom: none;\n}\n.branch-item[_ngcontent-%COMP%]   .mat-list-item-content[_ngcontent-%COMP%] {\n  padding: 0 !important;\n  height: auto !important;\n  display: flex;\n  align-items: center;\n  gap: 12px;\n}\n.branch-item[_ngcontent-%COMP%]   mat-icon[matListIcon][_ngcontent-%COMP%] {\n  margin-right: 0;\n}\n.branch-item[_ngcontent-%COMP%]   .branch-name-line[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n  padding: 4px 0;\n}\n.branch-item[_ngcontent-%COMP%]   .branch-name-line[_ngcontent-%COMP%]   .branch-name[_ngcontent-%COMP%] {\n  font-family: \"Courier New\", monospace;\n  font-size: 1.05em;\n  font-weight: 500;\n}\n.branch-item[_ngcontent-%COMP%]   .branch-name-line[_ngcontent-%COMP%]   .branch-badge[_ngcontent-%COMP%] {\n  font-size: 0.7em;\n  padding: 2px 6px;\n  border-radius: 3px;\n  font-weight: 600;\n  letter-spacing: 0.5px;\n}\n.branch-item[_ngcontent-%COMP%]   .branch-name-line[_ngcontent-%COMP%]   .branch-badge.current-badge[_ngcontent-%COMP%] {\n  background-color: var(--mde-accent-primary);\n  color: var(--mde-text-on-primary);\n}\n.branch-item[_ngcontent-%COMP%]   .branch-name-line[_ngcontent-%COMP%]   .branch-badge.remote-badge[_ngcontent-%COMP%] {\n  background-color: var(--mde-chip-bg);\n  color: var(--mde-text-primary);\n}\n.branch-item[_ngcontent-%COMP%]   .branch-info-line[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 12px;\n  font-size: 0.85em;\n  color: var(--mde-text-secondary);\n  padding: 2px 0;\n}\n.branch-item[_ngcontent-%COMP%]   .branch-info-line[_ngcontent-%COMP%]   .upstream-info[_ngcontent-%COMP%], .branch-item[_ngcontent-%COMP%]   .branch-info-line[_ngcontent-%COMP%]   .sync-info[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 4px;\n}\n.branch-item[_ngcontent-%COMP%]   .branch-info-line[_ngcontent-%COMP%]   .small-icon[_ngcontent-%COMP%] {\n  font-size: 16px;\n  height: 16px;\n  width: 16px;\n}\n.branch-item[_ngcontent-%COMP%]   .switch-button[_ngcontent-%COMP%] {\n  margin-left: auto;\n  color: var(--mde-accent-primary);\n}\n.branch-item[_ngcontent-%COMP%]   .switch-button[_ngcontent-%COMP%]:hover {\n  background-color: var(--mde-hover-overlay);\n}\n\n.empty-state[_ngcontent-%COMP%] {\n  display: flex;\n  flex-direction: column;\n  align-items: center;\n  justify-content: center;\n  padding: 60px 40px;\n  text-align: center;\n  border: 1px solid var(--mde-border-color);\n  border-top: none;\n  border-radius: 0 0 4px 4px;\n}\n.empty-state[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 64px;\n  height: 64px;\n  width: 64px;\n  color: var(--mde-text-hint);\n  margin-bottom: 16px;\n}\n.empty-state[_ngcontent-%COMP%]   p[_ngcontent-%COMP%] {\n  font-size: 1.1em;\n  color: var(--mde-text-secondary);\n  margin-bottom: 16px;\n}\n\n.switching-overlay[_ngcontent-%COMP%] {\n  position: absolute;\n  top: 0;\n  left: 0;\n  right: 0;\n  bottom: 0;\n  background-color: var(--mde-bg-primary);\n  display: flex;\n  flex-direction: column;\n  align-items: center;\n  justify-content: center;\n  gap: 16px;\n  z-index: 1000;\n}\n.switching-overlay[_ngcontent-%COMP%]   p[_ngcontent-%COMP%] {\n  font-size: 1.1em;\n  color: var(--mde-text-secondary);\n  font-weight: 500;\n}\n\nmat-dialog-actions[_ngcontent-%COMP%] {\n  padding: 16px 24px;\n  border-top: 1px solid var(--mde-border-color);\n}\nmat-dialog-actions[_ngcontent-%COMP%]   button[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n}\n\n@media (max-width: 768px) {\n  .branch-dialog-content[_ngcontent-%COMP%] {\n    min-width: 90vw;\n    max-height: 80vh;\n  }\n  .current-branch-card[_ngcontent-%COMP%], .search-field[_ngcontent-%COMP%], .branch-list-container[_ngcontent-%COMP%] {\n    margin-left: 16px;\n    margin-right: 16px;\n  }\n}\n.switch-note[_ngcontent-%COMP%], .switch-refusal[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: flex-start;\n  gap: 6px;\n  margin-bottom: 10px;\n  padding: 6px 8px;\n  border-radius: 4px;\n  font-size: 12px;\n  line-height: 1.35;\n}\n.switch-note[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%], .switch-refusal[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 16px;\n  width: 16px;\n  height: 16px;\n  flex: 0 0 auto;\n  margin-top: 1px;\n}\n\n.switch-note[_ngcontent-%COMP%] {\n  background: var(--mde-bg-tertiary);\n  color: var(--mde-text-secondary);\n}\n\n.switch-refusal[_ngcontent-%COMP%] {\n  background: var(--mde-warning-bg);\n  border-left: 3px solid var(--mde-warning-fg);\n  color: var(--mde-text-primary);\n}\n.switch-refusal[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: var(--mde-warning-fg);\n}\n\n.switch-confirm[_ngcontent-%COMP%] {\n  box-sizing: border-box;\n  max-width: 100%;\n  margin: 8px 0;\n  padding: 8px 12px;\n  border: 1px solid var(--mde-border-color, rgba(127, 127, 127, 0.3));\n  border-radius: 4px;\n}\n\n.switch-confirm-files[_ngcontent-%COMP%] {\n  max-height: 140px;\n  overflow: auto;\n  font-family: monospace;\n  font-size: 12px;\n}\n\n.switch-confirm-note[_ngcontent-%COMP%] {\n  opacity: 0.75;\n}\n\n.switch-confirm-actions[_ngcontent-%COMP%] {\n  display: flex;\n  justify-content: flex-end;\n  gap: 8px;\n}\n\n[_nghost-%COMP%] {\n  display: flex;\n  flex-direction: column;\n  height: 100%;\n}\n\n.branch-dialog-content[_ngcontent-%COMP%] {\n  flex: 1 1 auto;\n  display: flex;\n  flex-direction: column;\n  max-height: none !important;\n  min-width: 0;\n  overflow: hidden;\n}\n\n.bl-search[_ngcontent-%COMP%] {\n  flex: 0 0 auto;\n  margin: 4px 0 8px;\n}\n.bl-search[_ngcontent-%COMP%]   label[_ngcontent-%COMP%] {\n  display: block;\n  font-size: 12px;\n  opacity: 0.75;\n  margin-bottom: 4px;\n}\n\n.bl-search-box[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n  border: 1px solid rgba(127, 127, 127, 0.45);\n  border-radius: 6px;\n  padding: 4px 8px;\n}\n.bl-search-box[_ngcontent-%COMP%]   input[_ngcontent-%COMP%] {\n  flex: 1;\n  border: 0;\n  outline: 0;\n  background: transparent;\n  color: inherit;\n  font: inherit;\n  padding: 4px 0;\n  min-width: 0;\n}\n.bl-search-box[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  opacity: 0.6;\n}\n\n.bl-count[_ngcontent-%COMP%] {\n  font-size: 12px;\n  opacity: 0.7;\n  white-space: nowrap;\n}\n\n.bl-list[_ngcontent-%COMP%] {\n  flex: 1 1 auto;\n  overflow-y: auto;\n  min-height: 0;\n  padding-right: 4px;\n}\n\n.bl-section[_ngcontent-%COMP%] {\n  margin-bottom: 6px;\n}\n\n.bl-section-head[_ngcontent-%COMP%] {\n  position: sticky;\n  top: 0;\n  z-index: 1;\n  display: flex;\n  align-items: center;\n  gap: 6px;\n  width: 100%;\n  padding: 6px 4px;\n  border: 0;\n  cursor: pointer;\n  text-align: left;\n  background: var(--mat-dialog-container-color, var(--mdc-dialog-container-color, #fff));\n  color: inherit;\n  font: inherit;\n  border-bottom: 1px solid rgba(127, 127, 127, 0.25);\n}\n\n.bl-section-title[_ngcontent-%COMP%] {\n  font-weight: 600;\n}\n\n.bl-section-count[_ngcontent-%COMP%] {\n  font-size: 12px;\n  opacity: 0.7;\n  border: 1px solid rgba(127, 127, 127, 0.4);\n  border-radius: 10px;\n  padding: 0 7px;\n}\n\n.bl-section-icon[_ngcontent-%COMP%], .bl-chevron[_ngcontent-%COMP%] {\n  font-size: 20px;\n  width: 20px;\n  height: 20px;\n  opacity: 0.8;\n}\n\n.bl-section-hint[_ngcontent-%COMP%] {\n  font-size: 12px;\n  opacity: 0.7;\n  margin: 4px 0 4px 30px;\n}\n\n.bl-row[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: flex-start;\n  gap: 10px;\n  padding: 8px 6px 8px 8px;\n  border-radius: 6px;\n  cursor: pointer;\n}\n.bl-row[_ngcontent-%COMP%]:hover {\n  background: rgba(127, 127, 127, 0.12);\n}\n.bl-row.bl-row--current[_ngcontent-%COMP%] {\n  background: rgba(63, 81, 181, 0.1);\n  cursor: default;\n}\n.bl-row.bl-row--internal[_ngcontent-%COMP%] {\n  cursor: default;\n  opacity: 0.7;\n}\n.bl-row.bl-row--busy[_ngcontent-%COMP%] {\n  pointer-events: none;\n  opacity: 0.6;\n}\n\n.bl-icon[_ngcontent-%COMP%] {\n  flex: 0 0 auto;\n  margin-top: 2px;\n  font-size: 20px;\n  width: 20px;\n  height: 20px;\n  opacity: 0.8;\n}\n\n.bl-main[_ngcontent-%COMP%] {\n  flex: 1 1 auto;\n  min-width: 0;\n}\n\n.bl-name[_ngcontent-%COMP%] {\n  font-family: \"Cascadia Mono\", Consolas, \"DejaVu Sans Mono\", monospace;\n  font-size: 13px;\n  line-height: 1.35;\n  overflow-wrap: anywhere;\n  word-break: break-word;\n}\n\n.bl-meta[_ngcontent-%COMP%] {\n  display: flex;\n  flex-wrap: wrap;\n  align-items: center;\n  gap: 6px;\n  margin-top: 4px;\n  font-size: 12px;\n}\n\n.bl-tag[_ngcontent-%COMP%] {\n  border: 1px solid rgba(127, 127, 127, 0.45);\n  border-radius: 10px;\n  padding: 0 7px;\n  white-space: nowrap;\n  opacity: 0.85;\n}\n\n.bl-tag--current[_ngcontent-%COMP%] {\n  border-color: #3f51b5;\n  color: #3f51b5;\n  font-weight: 600;\n  opacity: 1;\n}\n\n.bl-tag--warn[_ngcontent-%COMP%] {\n  border-color: #b26a00;\n  color: #b26a00;\n  opacity: 1;\n}\n\n.bl-tag--copy[_ngcontent-%COMP%] {\n  border-color: #1565c0;\n  color: #1565c0;\n  opacity: 1;\n}\n\n.bl-date[_ngcontent-%COMP%] {\n  opacity: 0.7;\n  white-space: nowrap;\n}\n\n.bl-message[_ngcontent-%COMP%] {\n  opacity: 0.7;\n  min-width: 0;\n  overflow: hidden;\n  text-overflow: ellipsis;\n  white-space: nowrap;\n  max-width: 100%;\n}\n\n.bl-go[_ngcontent-%COMP%] {\n  flex: 0 0 auto;\n  align-self: center;\n}\n\n.dark-theme[_nghost-%COMP%]   .bl-tag--current[_ngcontent-%COMP%], .dark-theme   [_nghost-%COMP%]   .bl-tag--current[_ngcontent-%COMP%], .theme-dark[_nghost-%COMP%]   .bl-tag--current[_ngcontent-%COMP%], .theme-dark   [_nghost-%COMP%]   .bl-tag--current[_ngcontent-%COMP%] {\n  border-color: #9fa8da;\n  color: #9fa8da;\n}\n.dark-theme[_nghost-%COMP%]   .bl-tag--warn[_ngcontent-%COMP%], .dark-theme   [_nghost-%COMP%]   .bl-tag--warn[_ngcontent-%COMP%], .theme-dark[_nghost-%COMP%]   .bl-tag--warn[_ngcontent-%COMP%], .theme-dark   [_nghost-%COMP%]   .bl-tag--warn[_ngcontent-%COMP%] {\n  border-color: #ffb74d;\n  color: #ffb74d;\n}\n.dark-theme[_nghost-%COMP%]   .bl-tag--copy[_ngcontent-%COMP%], .dark-theme   [_nghost-%COMP%]   .bl-tag--copy[_ngcontent-%COMP%], .theme-dark[_nghost-%COMP%]   .bl-tag--copy[_ngcontent-%COMP%], .theme-dark   [_nghost-%COMP%]   .bl-tag--copy[_ngcontent-%COMP%] {\n  border-color: #64b5f6;\n  color: #64b5f6;\n}\n.dark-theme[_nghost-%COMP%]   .bl-row--current[_ngcontent-%COMP%], .dark-theme   [_nghost-%COMP%]   .bl-row--current[_ngcontent-%COMP%], .theme-dark[_nghost-%COMP%]   .bl-row--current[_ngcontent-%COMP%], .theme-dark   [_nghost-%COMP%]   .bl-row--current[_ngcontent-%COMP%] {\n  background: rgba(159, 168, 218, 0.14);\n}\n\n.bl-current[_ngcontent-%COMP%] {\n  flex: 0 0 auto;\n  display: flex;\n  flex-wrap: wrap;\n  align-items: center;\n  gap: 8px;\n  padding: 8px 10px;\n  margin-bottom: 8px;\n  border-radius: 6px;\n  background: rgba(63, 81, 181, 0.1);\n}\n.bl-current[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: #3f51b5;\n}\n\n.bl-current-label[_ngcontent-%COMP%] {\n  font-size: 12px;\n  opacity: 0.75;\n}\n\n.bl-current-name[_ngcontent-%COMP%] {\n  font-family: \"Cascadia Mono\", Consolas, \"DejaVu Sans Mono\", monospace;\n  font-weight: 600;\n  overflow-wrap: anywhere;\n}\n\n.dark-theme[_nghost-%COMP%]   .bl-current[_ngcontent-%COMP%], .dark-theme   [_nghost-%COMP%]   .bl-current[_ngcontent-%COMP%] {\n  background: rgba(159, 168, 218, 0.14);\n}\n.dark-theme[_nghost-%COMP%]   .bl-current[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%], .dark-theme   [_nghost-%COMP%]   .bl-current[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: #9fa8da;\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvZ2l0L2RpYWxvZ3MvZ2l0LWJyYW5jaC1kaWFsb2cvZ2l0LWJyYW5jaC1kaWFsb2cuY29tcG9uZW50LnNjc3MiXSwibmFtZXMiOltdLCJtYXBwaW5ncyI6IkFBQ0E7RUFDRSxhQUFBO0VBQ0EsbUJBQUE7RUFDQSxTQUFBO0VBQ0EsU0FBQTtFQUNBLGtCQUFBO0VBQ0EsZ0RBQUE7QUFBRjtBQUVFO0VBQ0UsZUFBQTtFQUNBLFlBQUE7RUFDQSxXQUFBO0FBQUo7O0FBS0E7RUFDRSxxQkFBQTtFQUNBLGdCQUFBO0VBQ0EsaUJBQUE7RUFDQSxnQkFBQTtFQUNBLGFBQUE7RUFDQSxzQkFBQTtFQUNBLGtCQUFBO0FBRkY7O0FBTUE7RUFDRSxpQkFBQTtFQUNBLDZEQUFBO0VBQ0EsWUFBQTtBQUhGO0FBS0U7RUFDRSxhQUFBO0FBSEo7QUFNRTtFQUNFLGFBQUE7RUFDQSxtQkFBQTtFQUNBLFNBQUE7RUFDQSxtQkFBQTtBQUpKO0FBTUk7RUFDRSxlQUFBO0VBQ0EsWUFBQTtFQUNBLFdBQUE7QUFKTjtBQU9JO0VBQ0UsYUFBQTtFQUNBLHNCQUFBO0VBQ0EsUUFBQTtBQUxOO0FBT007RUFDRSxpQkFBQTtFQUNBLFlBQUE7QUFMUjtBQVFNO0VBQ0UsZ0JBQUE7RUFDQSxnQkFBQTtFQUNBLHFDQUFBO0FBTlI7QUFZSTtFQUNFLGFBQUE7RUFDQSxRQUFBO0FBVk47QUFhSTtFQUNFLHFEQUFBO0VBQ0EsdUJBQUE7QUFYTjtBQWFNO0VBQ0UsZUFBQTtFQUNBLFlBQUE7RUFDQSxXQUFBO0VBQ0EsaUJBQUE7QUFYUjs7QUFrQkE7RUFDRSxtQkFBQTtFQUNBLHdCQUFBO0FBZkY7QUFpQkU7RUFDRSxpQkFBQTtBQWZKOztBQW9CQTtFQUNFLGFBQUE7RUFDQSxzQkFBQTtFQUNBLG1CQUFBO0VBQ0EsdUJBQUE7RUFDQSxrQkFBQTtFQUNBLFNBQUE7QUFqQkY7QUFtQkU7RUFDRSxnQ0FBQTtFQUNBLGdCQUFBO0FBakJKOztBQXNCQTtFQUNFLGlCQUFBO0VBQ0EscUNBQUE7QUFuQkY7QUFxQkU7RUFDRSxhQUFBO0VBQ0Esc0JBQUE7RUFDQSxtQkFBQTtFQUNBLHVCQUFBO0VBQ0EsYUFBQTtFQUNBLFNBQUE7QUFuQko7QUFxQkk7RUFDRSxlQUFBO0VBQ0EsWUFBQTtFQUNBLFdBQUE7QUFuQk47QUFzQkk7RUFDRSwwQkFBQTtFQUNBLGdCQUFBO0VBQ0EsU0FBQTtBQXBCTjs7QUEwQkE7RUFDRSxPQUFBO0VBQ0EsZ0JBQUE7RUFDQSxtQkFBQTtBQXZCRjtBQXlCRTtFQUNFLGlCQUFBO0VBQ0Esd0NBQUE7RUFDQSwwQkFBQTtFQUNBLGdCQUFBO0VBQ0EsZ0NBQUE7RUFDQSxnQkFBQTtBQXZCSjtBQTBCRTtFQUNFLHlDQUFBO0VBQ0EsZ0JBQUE7RUFDQSwwQkFBQTtBQXhCSjtBQTJCTTtFQUNFLHdDQUFBO0VBQ0EsZ0RBQUE7QUF6QlI7QUE0Qk07RUFDRSxnQkFBQTtFQUNBLGVBQUE7RUFDQSxZQUFBO0FBMUJSO0FBNEJRO0VBQ0UsVUFBQTtBQTFCVjtBQThCTTtFQUNFLDhCQUFBO0VBQ0EsZ0JBQUE7QUE1QlI7QUFnQ0k7RUFDRSxpQkFBQTtFQUNBLGVBQUE7RUFDQSxZQUFBO0VBQ0EsV0FBQTtBQTlCTjtBQWlDSTtFQUNFLGdCQUFBO0FBL0JOO0FBa0NJO0VBQ0UsZ0JBQUE7RUFDQSxpQkFBQTtFQUNBLGdDQUFBO0FBaENOO0FBb0NFO0VBQ0UsVUFBQTtBQWxDSjs7QUF1Q0E7RUFDRSxlQUFBO0VBQ0EseUJBQUE7RUFDQSxnREFBQTtFQUNBLDZCQUFBO0VBQ0EsdUJBQUE7RUFDQSxnQkFBQTtBQXBDRjtBQXNDRTtFQUNFLHFDQUFBO0FBcENKO0FBdUNFO0VBQ0Usd0NBQUE7RUFDQSxnREFBQTtBQXJDSjtBQXVDSTtFQUNFLHdDQUFBO0FBckNOO0FBeUNFO0VBQ0UsWUFBQTtFQUNBLG1CQUFBO0FBdkNKO0FBMENFO0VBQ0UsbUJBQUE7QUF4Q0o7QUEyQ0U7RUFDRSxxQkFBQTtFQUNBLHVCQUFBO0VBQ0EsYUFBQTtFQUNBLG1CQUFBO0VBQ0EsU0FBQTtBQXpDSjtBQTRDRTtFQUNFLGVBQUE7QUExQ0o7QUE2Q0U7RUFDRSxhQUFBO0VBQ0EsbUJBQUE7RUFDQSxRQUFBO0VBQ0EsY0FBQTtBQTNDSjtBQTZDSTtFQUNFLHFDQUFBO0VBQ0EsaUJBQUE7RUFDQSxnQkFBQTtBQTNDTjtBQThDSTtFQUNFLGdCQUFBO0VBQ0EsZ0JBQUE7RUFDQSxrQkFBQTtFQUNBLGdCQUFBO0VBQ0EscUJBQUE7QUE1Q047QUE4Q007RUFDRSwyQ0FBQTtFQUNBLGlDQUFBO0FBNUNSO0FBK0NNO0VBQ0Usb0NBQUE7RUFDQSw4QkFBQTtBQTdDUjtBQWtERTtFQUNFLGFBQUE7RUFDQSxtQkFBQTtFQUNBLFNBQUE7RUFDQSxpQkFBQTtFQUNBLGdDQUFBO0VBQ0EsY0FBQTtBQWhESjtBQWtESTs7RUFFRSxhQUFBO0VBQ0EsbUJBQUE7RUFDQSxRQUFBO0FBaEROO0FBbURJO0VBQ0UsZUFBQTtFQUNBLFlBQUE7RUFDQSxXQUFBO0FBakROO0FBcURFO0VBQ0UsaUJBQUE7RUFDQSxnQ0FBQTtBQW5ESjtBQXFESTtFQUNFLDBDQUFBO0FBbkROOztBQXlEQTtFQUNFLGFBQUE7RUFDQSxzQkFBQTtFQUNBLG1CQUFBO0VBQ0EsdUJBQUE7RUFDQSxrQkFBQTtFQUNBLGtCQUFBO0VBQ0EseUNBQUE7RUFDQSxnQkFBQTtFQUNBLDBCQUFBO0FBdERGO0FBd0RFO0VBQ0UsZUFBQTtFQUNBLFlBQUE7RUFDQSxXQUFBO0VBQ0EsMkJBQUE7RUFDQSxtQkFBQTtBQXRESjtBQXlERTtFQUNFLGdCQUFBO0VBQ0EsZ0NBQUE7RUFDQSxtQkFBQTtBQXZESjs7QUE0REE7RUFDRSxrQkFBQTtFQUNBLE1BQUE7RUFDQSxPQUFBO0VBQ0EsUUFBQTtFQUNBLFNBQUE7RUFDQSx1Q0FBQTtFQUNBLGFBQUE7RUFDQSxzQkFBQTtFQUNBLG1CQUFBO0VBQ0EsdUJBQUE7RUFDQSxTQUFBO0VBQ0EsYUFBQTtBQXpERjtBQTJERTtFQUNFLGdCQUFBO0VBQ0EsZ0NBQUE7RUFDQSxnQkFBQTtBQXpESjs7QUE4REE7RUFDRSxrQkFBQTtFQUNBLDZDQUFBO0FBM0RGO0FBNkRFO0VBQ0UsYUFBQTtFQUNBLG1CQUFBO0VBQ0EsUUFBQTtBQTNESjs7QUFnRUE7RUFDRTtJQUNFLGVBQUE7SUFDQSxnQkFBQTtFQTdERjtFQWdFQTs7O0lBR0UsaUJBQUE7SUFDQSxrQkFBQTtFQTlERjtBQUNGO0FBa0VBOztFQUVFLGFBQUE7RUFDQSx1QkFBQTtFQUNBLFFBQUE7RUFDQSxtQkFBQTtFQUNBLGdCQUFBO0VBQ0Esa0JBQUE7RUFDQSxlQUFBO0VBQ0EsaUJBQUE7QUFoRUY7QUFrRUU7O0VBQVcsZUFBQTtFQUFpQixXQUFBO0VBQWEsWUFBQTtFQUFjLGNBQUE7RUFBZ0IsZUFBQTtBQTFEekU7O0FBNkRBO0VBQ0Usa0NBQUE7RUFDQSxnQ0FBQTtBQTFERjs7QUE2REE7RUFDRSxpQ0FBQTtFQUNBLDRDQUFBO0VBQ0EsOEJBQUE7QUExREY7QUE0REU7RUFBVyw0QkFBQTtBQXpEYjs7QUE0REE7RUFDRSxzQkFBQTtFQUNBLGVBQUE7RUFDQSxhQUFBO0VBQ0EsaUJBQUE7RUFDQSxtRUFBQTtFQUNBLGtCQUFBO0FBekRGOztBQTJEQTtFQUF3QixpQkFBQTtFQUFtQixjQUFBO0VBQWdCLHNCQUFBO0VBQXdCLGVBQUE7QUFwRG5GOztBQXFEQTtFQUF1QixhQUFBO0FBakR2Qjs7QUFrREE7RUFBMEIsYUFBQTtFQUFlLHlCQUFBO0VBQTJCLFFBQUE7QUE1Q3BFOztBQWdEQTtFQUFRLGFBQUE7RUFBZSxzQkFBQTtFQUF3QixZQUFBO0FBMUMvQzs7QUEyQ0E7RUFDRSxjQUFBO0VBQ0EsYUFBQTtFQUNBLHNCQUFBO0VBQ0EsMkJBQUE7RUFDQSxZQUFBO0VBQ0EsZ0JBQUE7QUF4Q0Y7O0FBMENBO0VBQ0UsY0FBQTtFQUNBLGlCQUFBO0FBdkNGO0FBd0NFO0VBQVEsY0FBQTtFQUFnQixlQUFBO0VBQWlCLGFBQUE7RUFBYyxrQkFBQTtBQWxDekQ7O0FBb0NBO0VBQ0UsYUFBQTtFQUFlLG1CQUFBO0VBQXFCLFFBQUE7RUFDcEMsMkNBQUE7RUFBeUMsa0JBQUE7RUFBb0IsZ0JBQUE7QUE3Qi9EO0FBOEJFO0VBQVEsT0FBQTtFQUFTLFNBQUE7RUFBVyxVQUFBO0VBQVksdUJBQUE7RUFBeUIsY0FBQTtFQUFnQixhQUFBO0VBQWUsY0FBQTtFQUFnQixZQUFBO0FBcEJsSDtBQXFCRTtFQUFXLFlBQUE7QUFsQmI7O0FBb0JBO0VBQVksZUFBQTtFQUFpQixZQUFBO0VBQWEsbUJBQUE7QUFkMUM7O0FBZUE7RUFBVyxjQUFBO0VBQWdCLGdCQUFBO0VBQWtCLGFBQUE7RUFBZSxrQkFBQTtBQVI1RDs7QUFTQTtFQUFjLGtCQUFBO0FBTGQ7O0FBTUE7RUFDRSxnQkFBQTtFQUFrQixNQUFBO0VBQVEsVUFBQTtFQUMxQixhQUFBO0VBQWUsbUJBQUE7RUFBcUIsUUFBQTtFQUFVLFdBQUE7RUFDOUMsZ0JBQUE7RUFBa0IsU0FBQTtFQUFXLGVBQUE7RUFBaUIsZ0JBQUE7RUFDOUMsc0ZBQUE7RUFBd0YsY0FBQTtFQUFnQixhQUFBO0VBQ3hHLGtEQUFBO0FBT0Y7O0FBTEE7RUFBb0IsZ0JBQUE7QUFTcEI7O0FBUkE7RUFBb0IsZUFBQTtFQUFpQixZQUFBO0VBQWEsMENBQUE7RUFBd0MsbUJBQUE7RUFBcUIsY0FBQTtBQWdCL0c7O0FBZkE7RUFBZ0MsZUFBQTtFQUFpQixXQUFBO0VBQWEsWUFBQTtFQUFjLFlBQUE7QUFzQjVFOztBQXJCQTtFQUFtQixlQUFBO0VBQWlCLFlBQUE7RUFBYSxzQkFBQTtBQTJCakQ7O0FBMUJBO0VBQ0UsYUFBQTtFQUFlLHVCQUFBO0VBQXlCLFNBQUE7RUFDeEMsd0JBQUE7RUFBMEIsa0JBQUE7RUFBb0IsZUFBQTtBQWlDaEQ7QUFoQ0U7RUFBVSxxQ0FBQTtBQW1DWjtBQWxDRTtFQUFvQixrQ0FBQTtFQUFpQyxlQUFBO0FBc0N2RDtBQXJDRTtFQUFxQixlQUFBO0VBQWlCLFlBQUE7QUF5Q3hDO0FBeENFO0VBQWlCLG9CQUFBO0VBQXNCLFlBQUE7QUE0Q3pDOztBQTFDQTtFQUFXLGNBQUE7RUFBZ0IsZUFBQTtFQUFpQixlQUFBO0VBQWlCLFdBQUE7RUFBYSxZQUFBO0VBQWMsWUFBQTtBQW1EeEY7O0FBbERBO0VBQVcsY0FBQTtFQUFnQixZQUFBO0FBdUQzQjs7QUF0REE7RUFDRSxxRUFBQTtFQUF1RSxlQUFBO0VBQWlCLGlCQUFBO0VBQ3hGLHVCQUFBO0VBQXlCLHNCQUFBO0FBNEQzQjs7QUExREE7RUFBVyxhQUFBO0VBQWUsZUFBQTtFQUFpQixtQkFBQTtFQUFxQixRQUFBO0VBQVUsZUFBQTtFQUFpQixlQUFBO0FBbUUzRjs7QUFsRUE7RUFBVSwyQ0FBQTtFQUF5QyxtQkFBQTtFQUFxQixjQUFBO0VBQWdCLG1CQUFBO0VBQXFCLGFBQUE7QUEwRTdHOztBQXpFQTtFQUFtQixxQkFBQTtFQUF1QixjQUFBO0VBQWdCLGdCQUFBO0VBQWtCLFVBQUE7QUFnRjVFOztBQS9FQTtFQUFnQixxQkFBQTtFQUF1QixjQUFBO0VBQWdCLFVBQUE7QUFxRnZEOztBQXBGQTtFQUFnQixxQkFBQTtFQUF1QixjQUFBO0VBQWdCLFVBQUE7QUEwRnZEOztBQXpGQTtFQUFXLFlBQUE7RUFBYSxtQkFBQTtBQThGeEI7O0FBN0ZBO0VBQWMsWUFBQTtFQUFhLFlBQUE7RUFBYyxnQkFBQTtFQUFrQix1QkFBQTtFQUF5QixtQkFBQTtFQUFxQixlQUFBO0FBc0d6Rzs7QUFyR0E7RUFBUyxjQUFBO0VBQWdCLGtCQUFBO0FBMEd6Qjs7QUF4R0U7RUFBbUIscUJBQUE7RUFBdUIsY0FBQTtBQTZHNUM7QUE1R0U7RUFBZ0IscUJBQUE7RUFBdUIsY0FBQTtBQWdIekM7QUEvR0U7RUFBZ0IscUJBQUE7RUFBdUIsY0FBQTtBQW1IekM7QUFsSEU7RUFBbUIscUNBQUE7QUFxSHJCOztBQW5IQTtFQUNFLGNBQUE7RUFBZ0IsYUFBQTtFQUFlLGVBQUE7RUFBaUIsbUJBQUE7RUFBcUIsUUFBQTtFQUNyRSxpQkFBQTtFQUFtQixrQkFBQTtFQUFvQixrQkFBQTtFQUFvQixrQ0FBQTtBQTZIN0Q7QUE1SEU7RUFBVyxjQUFBO0FBK0hiOztBQTdIQTtFQUFvQixlQUFBO0VBQWlCLGFBQUE7QUFrSXJDOztBQWpJQTtFQUFtQixxRUFBQTtFQUF1RSxnQkFBQTtFQUFrQix1QkFBQTtBQXVJNUc7O0FBdElBO0VBQXlDLHFDQUFBO0FBMEl6QztBQTFJNEU7RUFBVyxjQUFBO0FBNkl2RiIsInNvdXJjZXNDb250ZW50IjpbIi8vIERpYWxvZyBUaXRsZVxuaDIubWF0LWRpYWxvZy10aXRsZSB7XG4gIGRpc3BsYXk6IGZsZXg7XG4gIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gIGdhcDogMTJweDtcbiAgbWFyZ2luOiAwO1xuICBwYWRkaW5nOiAxNnB4IDI0cHg7XG4gIGJvcmRlci1ib3R0b206IDFweCBzb2xpZCB2YXIoLS1tZGUtYm9yZGVyLWNvbG9yKTtcblxuICAuZGlhbG9nLWljb24ge1xuICAgIGZvbnQtc2l6ZTogMjhweDtcbiAgICBoZWlnaHQ6IDI4cHg7XG4gICAgd2lkdGg6IDI4cHg7XG4gIH1cbn1cblxuLy8gRGlhbG9nIENvbnRlbnRcbi5icmFuY2gtZGlhbG9nLWNvbnRlbnQge1xuICBwYWRkaW5nOiAwICFpbXBvcnRhbnQ7XG4gIG1pbi13aWR0aDogNjAwcHg7XG4gIG1pbi1oZWlnaHQ6IDQwMHB4O1xuICBtYXgtaGVpZ2h0OiA3MHZoO1xuICBkaXNwbGF5OiBmbGV4O1xuICBmbGV4LWRpcmVjdGlvbjogY29sdW1uO1xuICBwb3NpdGlvbjogcmVsYXRpdmU7XG59XG5cbi8vIEN1cnJlbnQgQnJhbmNoIFN1bW1hcnkgQ2FyZFxuLmN1cnJlbnQtYnJhbmNoLWNhcmQge1xuICBtYXJnaW46IDE2cHggMjRweDtcbiAgYmFja2dyb3VuZDogbGluZWFyLWdyYWRpZW50KDEzNWRlZywgIzY2N2VlYSAwJSwgIzc2NGJhMiAxMDAlKTtcbiAgY29sb3I6IHdoaXRlO1xuXG4gIC5tYXQtY2FyZC1jb250ZW50IHtcbiAgICBwYWRkaW5nOiAxNnB4O1xuICB9XG5cbiAgLmN1cnJlbnQtYnJhbmNoLWhlYWRlciB7XG4gICAgZGlzcGxheTogZmxleDtcbiAgICBhbGlnbi1pdGVtczogY2VudGVyO1xuICAgIGdhcDogMTJweDtcbiAgICBtYXJnaW4tYm90dG9tOiAxMnB4O1xuXG4gICAgbWF0LWljb24ge1xuICAgICAgZm9udC1zaXplOiAzMnB4O1xuICAgICAgaGVpZ2h0OiAzMnB4O1xuICAgICAgd2lkdGg6IDMycHg7XG4gICAgfVxuXG4gICAgLmJyYW5jaC1kZXRhaWxzIHtcbiAgICAgIGRpc3BsYXk6IGZsZXg7XG4gICAgICBmbGV4LWRpcmVjdGlvbjogY29sdW1uO1xuICAgICAgZ2FwOiA0cHg7XG5cbiAgICAgIC5jdXJyZW50LWxhYmVsIHtcbiAgICAgICAgZm9udC1zaXplOiAwLjg1ZW07XG4gICAgICAgIG9wYWNpdHk6IDAuOTtcbiAgICAgIH1cblxuICAgICAgLmN1cnJlbnQtYnJhbmNoLW5hbWUge1xuICAgICAgICBmb250LXNpemU6IDEuM2VtO1xuICAgICAgICBmb250LXdlaWdodDogNjAwO1xuICAgICAgICBmb250LWZhbWlseTogJ0NvdXJpZXIgTmV3JywgbW9ub3NwYWNlO1xuICAgICAgfVxuICAgIH1cbiAgfVxuXG4gIC5icmFuY2gtc3RhdHMge1xuICAgIG1hdC1jaGlwLWxpc3Qge1xuICAgICAgZGlzcGxheTogZmxleDtcbiAgICAgIGdhcDogOHB4O1xuICAgIH1cblxuICAgIG1hdC1jaGlwIHtcbiAgICAgIGJhY2tncm91bmQtY29sb3I6IHJnYmEoMjU1LCAyNTUsIDI1NSwgMC4yKSAhaW1wb3J0YW50O1xuICAgICAgY29sb3I6IHdoaXRlICFpbXBvcnRhbnQ7XG5cbiAgICAgIG1hdC1pY29uIHtcbiAgICAgICAgZm9udC1zaXplOiAxOHB4O1xuICAgICAgICBoZWlnaHQ6IDE4cHg7XG4gICAgICAgIHdpZHRoOiAxOHB4O1xuICAgICAgICBtYXJnaW4tcmlnaHQ6IDRweDtcbiAgICAgIH1cbiAgICB9XG4gIH1cbn1cblxuLy8gU2VhcmNoIEZpZWxkXG4uc2VhcmNoLWZpZWxkIHtcbiAgbWFyZ2luOiAxNnB4IDI0cHggMDtcbiAgd2lkdGg6IGNhbGMoMTAwJSAtIDQ4cHgpO1xuXG4gIC5tYXQtZm9ybS1maWVsZC13cmFwcGVyIHtcbiAgICBwYWRkaW5nLWJvdHRvbTogMDtcbiAgfVxufVxuXG4vLyBMb2FkaW5nIENvbnRhaW5lclxuLmxvYWRpbmctY29udGFpbmVyIHtcbiAgZGlzcGxheTogZmxleDtcbiAgZmxleC1kaXJlY3Rpb246IGNvbHVtbjtcbiAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAganVzdGlmeS1jb250ZW50OiBjZW50ZXI7XG4gIHBhZGRpbmc6IDYwcHggNDBweDtcbiAgZ2FwOiAxNnB4O1xuXG4gIHAge1xuICAgIGNvbG9yOiB2YXIoLS1tZGUtdGV4dC1zZWNvbmRhcnkpO1xuICAgIGZvbnQtc2l6ZTogMS4xZW07XG4gIH1cbn1cblxuLy8gRXJyb3IgQ2FyZFxuLmVycm9yLWNhcmQge1xuICBtYXJnaW46IDE2cHggMjRweDtcbiAgYm9yZGVyOiAycHggc29saWQgdmFyKC0tbWRlLWVycm9yLWZnKTtcblxuICAubWF0LWNhcmQtY29udGVudCB7XG4gICAgZGlzcGxheTogZmxleDtcbiAgICBmbGV4LWRpcmVjdGlvbjogY29sdW1uO1xuICAgIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gICAganVzdGlmeS1jb250ZW50OiBjZW50ZXI7XG4gICAgcGFkZGluZzogNDBweDtcbiAgICBnYXA6IDE2cHg7XG5cbiAgICBtYXQtaWNvbiB7XG4gICAgICBmb250LXNpemU6IDQ4cHg7XG4gICAgICBoZWlnaHQ6IDQ4cHg7XG4gICAgICB3aWR0aDogNDhweDtcbiAgICB9XG5cbiAgICBwIHtcbiAgICAgIGNvbG9yOiB2YXIoLS1tZGUtZXJyb3ItZmcpO1xuICAgICAgZm9udC1zaXplOiAxLjFlbTtcbiAgICAgIG1hcmdpbjogMDtcbiAgICB9XG4gIH1cbn1cblxuLy8gQnJhbmNoIExpc3QgQ29udGFpbmVyXG4uYnJhbmNoLWxpc3QtY29udGFpbmVyIHtcbiAgZmxleDogMTtcbiAgb3ZlcmZsb3cteTogYXV0bztcbiAgbWFyZ2luOiAwIDI0cHggMTZweDtcblxuICAuYnJhbmNoLWNvdW50IHtcbiAgICBwYWRkaW5nOiA4cHggMTZweDtcbiAgICBiYWNrZ3JvdW5kLWNvbG9yOiB2YXIoLS1tZGUtYmctdGVydGlhcnkpO1xuICAgIGJvcmRlci1yYWRpdXM6IDRweCA0cHggMCAwO1xuICAgIGZvbnQtc2l6ZTogMC45ZW07XG4gICAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7XG4gICAgZm9udC13ZWlnaHQ6IDUwMDtcbiAgfVxuXG4gIC5icmFuY2gtdGFicyB7XG4gICAgYm9yZGVyOiAxcHggc29saWQgdmFyKC0tbWRlLWJvcmRlci1jb2xvcik7XG4gICAgYm9yZGVyLXRvcDogbm9uZTtcbiAgICBib3JkZXItcmFkaXVzOiAwIDAgNHB4IDRweDtcblxuICAgIDo6bmctZGVlcCB7XG4gICAgICAubWF0LXRhYi1oZWFkZXIge1xuICAgICAgICBiYWNrZ3JvdW5kLWNvbG9yOiB2YXIoLS1tZGUtYmctdGVydGlhcnkpO1xuICAgICAgICBib3JkZXItYm90dG9tOiAxcHggc29saWQgdmFyKC0tbWRlLWJvcmRlci1jb2xvcik7XG4gICAgICB9XG5cbiAgICAgIC5tYXQtdGFiLWxhYmVsIHtcbiAgICAgICAgbWluLXdpZHRoOiAxMjBweDtcbiAgICAgICAgcGFkZGluZzogMCAxNnB4O1xuICAgICAgICBvcGFjaXR5OiAwLjg7XG5cbiAgICAgICAgJi5tYXQtdGFiLWxhYmVsLWFjdGl2ZSB7XG4gICAgICAgICAgb3BhY2l0eTogMTtcbiAgICAgICAgfVxuICAgICAgfVxuXG4gICAgICAubWF0LXRhYi1ib2R5LXdyYXBwZXIge1xuICAgICAgICBtYXgtaGVpZ2h0OiBjYWxjKDcwdmggLSAzMDBweCk7XG4gICAgICAgIG92ZXJmbG93LXk6IGF1dG87XG4gICAgICB9XG4gICAgfVxuXG4gICAgLnRhYi1pY29uIHtcbiAgICAgIG1hcmdpbi1yaWdodDogOHB4O1xuICAgICAgZm9udC1zaXplOiAxOHB4O1xuICAgICAgaGVpZ2h0OiAxOHB4O1xuICAgICAgd2lkdGg6IDE4cHg7XG4gICAgfVxuXG4gICAgLnRhYi1sYWJlbCB7XG4gICAgICBmb250LXdlaWdodDogNTAwO1xuICAgIH1cblxuICAgIC50YWItY291bnQge1xuICAgICAgbWFyZ2luLWxlZnQ6IDRweDtcbiAgICAgIGZvbnQtc2l6ZTogMC44NWVtO1xuICAgICAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7XG4gICAgfVxuICB9XG5cbiAgLmJyYW5jaC1saXN0IHtcbiAgICBwYWRkaW5nOiAwO1xuICB9XG59XG5cbi8vIEJyYW5jaCBMaXN0IEl0ZW1zXG4uYnJhbmNoLWl0ZW0ge1xuICBjdXJzb3I6IHBvaW50ZXI7XG4gIHRyYW5zaXRpb246IGFsbCAwLjJzIGVhc2U7XG4gIGJvcmRlci1ib3R0b206IDFweCBzb2xpZCB2YXIoLS1tZGUtYm9yZGVyLWNvbG9yKTtcbiAgcGFkZGluZzogMTJweCAxNnB4ICFpbXBvcnRhbnQ7XG4gIGhlaWdodDogYXV0byAhaW1wb3J0YW50O1xuICBtaW4taGVpZ2h0OiA2MHB4O1xuXG4gICY6aG92ZXI6bm90KC5kaXNhYmxlZCkge1xuICAgIGJhY2tncm91bmQtY29sb3I6IHZhcigtLW1kZS1iZy1ob3Zlcik7XG4gIH1cblxuICAmLmN1cnJlbnQge1xuICAgIGJhY2tncm91bmQtY29sb3I6IHZhcigtLW1kZS1iZy1zZWxlY3RlZCk7XG4gICAgYm9yZGVyLWxlZnQ6IDRweCBzb2xpZCB2YXIoLS1tZGUtYWNjZW50LXByaW1hcnkpO1xuXG4gICAgJjpob3ZlciB7XG4gICAgICBiYWNrZ3JvdW5kLWNvbG9yOiB2YXIoLS1tZGUtYmctc2VsZWN0ZWQpO1xuICAgIH1cbiAgfVxuXG4gICYuZGlzYWJsZWQge1xuICAgIG9wYWNpdHk6IDAuNTtcbiAgICBjdXJzb3I6IG5vdC1hbGxvd2VkO1xuICB9XG5cbiAgJjpsYXN0LWNoaWxkIHtcbiAgICBib3JkZXItYm90dG9tOiBub25lO1xuICB9XG5cbiAgLm1hdC1saXN0LWl0ZW0tY29udGVudCB7XG4gICAgcGFkZGluZzogMCAhaW1wb3J0YW50O1xuICAgIGhlaWdodDogYXV0byAhaW1wb3J0YW50O1xuICAgIGRpc3BsYXk6IGZsZXg7XG4gICAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAgICBnYXA6IDEycHg7XG4gIH1cblxuICBtYXQtaWNvblttYXRMaXN0SWNvbl0ge1xuICAgIG1hcmdpbi1yaWdodDogMDtcbiAgfVxuXG4gIC5icmFuY2gtbmFtZS1saW5lIHtcbiAgICBkaXNwbGF5OiBmbGV4O1xuICAgIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gICAgZ2FwOiA4cHg7XG4gICAgcGFkZGluZzogNHB4IDA7XG5cbiAgICAuYnJhbmNoLW5hbWUge1xuICAgICAgZm9udC1mYW1pbHk6ICdDb3VyaWVyIE5ldycsIG1vbm9zcGFjZTtcbiAgICAgIGZvbnQtc2l6ZTogMS4wNWVtO1xuICAgICAgZm9udC13ZWlnaHQ6IDUwMDtcbiAgICB9XG5cbiAgICAuYnJhbmNoLWJhZGdlIHtcbiAgICAgIGZvbnQtc2l6ZTogMC43ZW07XG4gICAgICBwYWRkaW5nOiAycHggNnB4O1xuICAgICAgYm9yZGVyLXJhZGl1czogM3B4O1xuICAgICAgZm9udC13ZWlnaHQ6IDYwMDtcbiAgICAgIGxldHRlci1zcGFjaW5nOiAwLjVweDtcblxuICAgICAgJi5jdXJyZW50LWJhZGdlIHtcbiAgICAgICAgYmFja2dyb3VuZC1jb2xvcjogdmFyKC0tbWRlLWFjY2VudC1wcmltYXJ5KTtcbiAgICAgICAgY29sb3I6IHZhcigtLW1kZS10ZXh0LW9uLXByaW1hcnkpO1xuICAgICAgfVxuXG4gICAgICAmLnJlbW90ZS1iYWRnZSB7XG4gICAgICAgIGJhY2tncm91bmQtY29sb3I6IHZhcigtLW1kZS1jaGlwLWJnKTtcbiAgICAgICAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXByaW1hcnkpO1xuICAgICAgfVxuICAgIH1cbiAgfVxuXG4gIC5icmFuY2gtaW5mby1saW5lIHtcbiAgICBkaXNwbGF5OiBmbGV4O1xuICAgIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gICAgZ2FwOiAxMnB4O1xuICAgIGZvbnQtc2l6ZTogMC44NWVtO1xuICAgIGNvbG9yOiB2YXIoLS1tZGUtdGV4dC1zZWNvbmRhcnkpO1xuICAgIHBhZGRpbmc6IDJweCAwO1xuXG4gICAgLnVwc3RyZWFtLWluZm8sXG4gICAgLnN5bmMtaW5mbyB7XG4gICAgICBkaXNwbGF5OiBmbGV4O1xuICAgICAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAgICAgIGdhcDogNHB4O1xuICAgIH1cblxuICAgIC5zbWFsbC1pY29uIHtcbiAgICAgIGZvbnQtc2l6ZTogMTZweDtcbiAgICAgIGhlaWdodDogMTZweDtcbiAgICAgIHdpZHRoOiAxNnB4O1xuICAgIH1cbiAgfVxuXG4gIC5zd2l0Y2gtYnV0dG9uIHtcbiAgICBtYXJnaW4tbGVmdDogYXV0bztcbiAgICBjb2xvcjogdmFyKC0tbWRlLWFjY2VudC1wcmltYXJ5KTtcblxuICAgICY6aG92ZXIge1xuICAgICAgYmFja2dyb3VuZC1jb2xvcjogdmFyKC0tbWRlLWhvdmVyLW92ZXJsYXkpO1xuICAgIH1cbiAgfVxufVxuXG4vLyBFbXB0eSBTdGF0ZVxuLmVtcHR5LXN0YXRlIHtcbiAgZGlzcGxheTogZmxleDtcbiAgZmxleC1kaXJlY3Rpb246IGNvbHVtbjtcbiAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAganVzdGlmeS1jb250ZW50OiBjZW50ZXI7XG4gIHBhZGRpbmc6IDYwcHggNDBweDtcbiAgdGV4dC1hbGlnbjogY2VudGVyO1xuICBib3JkZXI6IDFweCBzb2xpZCB2YXIoLS1tZGUtYm9yZGVyLWNvbG9yKTtcbiAgYm9yZGVyLXRvcDogbm9uZTtcbiAgYm9yZGVyLXJhZGl1czogMCAwIDRweCA0cHg7XG5cbiAgbWF0LWljb24ge1xuICAgIGZvbnQtc2l6ZTogNjRweDtcbiAgICBoZWlnaHQ6IDY0cHg7XG4gICAgd2lkdGg6IDY0cHg7XG4gICAgY29sb3I6IHZhcigtLW1kZS10ZXh0LWhpbnQpO1xuICAgIG1hcmdpbi1ib3R0b206IDE2cHg7XG4gIH1cblxuICBwIHtcbiAgICBmb250LXNpemU6IDEuMWVtO1xuICAgIGNvbG9yOiB2YXIoLS1tZGUtdGV4dC1zZWNvbmRhcnkpO1xuICAgIG1hcmdpbi1ib3R0b206IDE2cHg7XG4gIH1cbn1cblxuLy8gU3dpdGNoaW5nIE92ZXJsYXlcbi5zd2l0Y2hpbmctb3ZlcmxheSB7XG4gIHBvc2l0aW9uOiBhYnNvbHV0ZTtcbiAgdG9wOiAwO1xuICBsZWZ0OiAwO1xuICByaWdodDogMDtcbiAgYm90dG9tOiAwO1xuICBiYWNrZ3JvdW5kLWNvbG9yOiB2YXIoLS1tZGUtYmctcHJpbWFyeSk7XG4gIGRpc3BsYXk6IGZsZXg7XG4gIGZsZXgtZGlyZWN0aW9uOiBjb2x1bW47XG4gIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gIGp1c3RpZnktY29udGVudDogY2VudGVyO1xuICBnYXA6IDE2cHg7XG4gIHotaW5kZXg6IDEwMDA7XG5cbiAgcCB7XG4gICAgZm9udC1zaXplOiAxLjFlbTtcbiAgICBjb2xvcjogdmFyKC0tbWRlLXRleHQtc2Vjb25kYXJ5KTtcbiAgICBmb250LXdlaWdodDogNTAwO1xuICB9XG59XG5cbi8vIERpYWxvZyBBY3Rpb25zXG5tYXQtZGlhbG9nLWFjdGlvbnMge1xuICBwYWRkaW5nOiAxNnB4IDI0cHg7XG4gIGJvcmRlci10b3A6IDFweCBzb2xpZCB2YXIoLS1tZGUtYm9yZGVyLWNvbG9yKTtcblxuICBidXR0b24ge1xuICAgIGRpc3BsYXk6IGZsZXg7XG4gICAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAgICBnYXA6IDhweDtcbiAgfVxufVxuXG4vLyBSZXNwb25zaXZlIGFkanVzdG1lbnRzXG5AbWVkaWEgKG1heC13aWR0aDogNzY4cHgpIHtcbiAgLmJyYW5jaC1kaWFsb2ctY29udGVudCB7XG4gICAgbWluLXdpZHRoOiA5MHZ3O1xuICAgIG1heC1oZWlnaHQ6IDgwdmg7XG4gIH1cblxuICAuY3VycmVudC1icmFuY2gtY2FyZCxcbiAgLnNlYXJjaC1maWVsZCxcbiAgLmJyYW5jaC1saXN0LWNvbnRhaW5lciB7XG4gICAgbWFyZ2luLWxlZnQ6IDE2cHg7XG4gICAgbWFyZ2luLXJpZ2h0OiAxNnB4O1xuICB9XG59XG5cbi8vIENvc2EgY29tcG9ydGEgaWwgY2FtYmlvIGRpIHJhbW8sIGUgcGVyY2jDg8KpIMODwqggc3RhdG8gcmlmaXV0YXRvOiB0ZXN0byBkYSBsZWdnZXJlLCBub24gdW4gdG9vbHRpcC5cbi5zd2l0Y2gtbm90ZSxcbi5zd2l0Y2gtcmVmdXNhbCB7XG4gIGRpc3BsYXk6IGZsZXg7XG4gIGFsaWduLWl0ZW1zOiBmbGV4LXN0YXJ0O1xuICBnYXA6IDZweDtcbiAgbWFyZ2luLWJvdHRvbTogMTBweDtcbiAgcGFkZGluZzogNnB4IDhweDtcbiAgYm9yZGVyLXJhZGl1czogNHB4O1xuICBmb250LXNpemU6IDEycHg7XG4gIGxpbmUtaGVpZ2h0OiAxLjM1O1xuXG4gIG1hdC1pY29uIHsgZm9udC1zaXplOiAxNnB4OyB3aWR0aDogMTZweDsgaGVpZ2h0OiAxNnB4OyBmbGV4OiAwIDAgYXV0bzsgbWFyZ2luLXRvcDogMXB4OyB9XG59XG5cbi5zd2l0Y2gtbm90ZSB7XG4gIGJhY2tncm91bmQ6IHZhcigtLW1kZS1iZy10ZXJ0aWFyeSk7XG4gIGNvbG9yOiB2YXIoLS1tZGUtdGV4dC1zZWNvbmRhcnkpO1xufVxuXG4uc3dpdGNoLXJlZnVzYWwge1xuICBiYWNrZ3JvdW5kOiB2YXIoLS1tZGUtd2FybmluZy1iZyk7XG4gIGJvcmRlci1sZWZ0OiAzcHggc29saWQgdmFyKC0tbWRlLXdhcm5pbmctZmcpO1xuICBjb2xvcjogdmFyKC0tbWRlLXRleHQtcHJpbWFyeSk7XG5cbiAgbWF0LWljb24geyBjb2xvcjogdmFyKC0tbWRlLXdhcm5pbmctZmcpOyB9XG59XG5cbi5zd2l0Y2gtY29uZmlybSB7XG4gIGJveC1zaXppbmc6IGJvcmRlci1ib3g7XG4gIG1heC13aWR0aDogMTAwJTtcbiAgbWFyZ2luOiA4cHggMDtcbiAgcGFkZGluZzogOHB4IDEycHg7XG4gIGJvcmRlcjogMXB4IHNvbGlkIHZhcigtLW1kZS1ib3JkZXItY29sb3IsIHJnYmEoMTI3LCAxMjcsIDEyNywgMC4zKSk7XG4gIGJvcmRlci1yYWRpdXM6IDRweDtcbn1cbi5zd2l0Y2gtY29uZmlybS1maWxlcyB7IG1heC1oZWlnaHQ6IDE0MHB4OyBvdmVyZmxvdzogYXV0bzsgZm9udC1mYW1pbHk6IG1vbm9zcGFjZTsgZm9udC1zaXplOiAxMnB4OyB9XG4uc3dpdGNoLWNvbmZpcm0tbm90ZSB7IG9wYWNpdHk6IDAuNzU7IH1cbi5zd2l0Y2gtY29uZmlybS1hY3Rpb25zIHsgZGlzcGxheTogZmxleDsganVzdGlmeS1jb250ZW50OiBmbGV4LWVuZDsgZ2FwOiA4cHg7IH1cblxuXG4vLyAtLS0tIExpc3RhIGRlaSByYW1pICgwOS8xMi8yMDI2KTogbGEgZmluZXN0cmEgcHJlbmRlIGwnYWx0ZXp6YSBjaGUgaGEsIGxhIGxpc3RhIGlsIHJlc3RvOyBpIG5vbWkgc2kgbGVnZ29ubyBpbnRlcmkuIC0tLS1cbjpob3N0IHsgZGlzcGxheTogZmxleDsgZmxleC1kaXJlY3Rpb246IGNvbHVtbjsgaGVpZ2h0OiAxMDAlOyB9XG4uYnJhbmNoLWRpYWxvZy1jb250ZW50IHtcbiAgZmxleDogMSAxIGF1dG87XG4gIGRpc3BsYXk6IGZsZXg7XG4gIGZsZXgtZGlyZWN0aW9uOiBjb2x1bW47XG4gIG1heC1oZWlnaHQ6IG5vbmUgIWltcG9ydGFudDtcbiAgbWluLXdpZHRoOiAwO1xuICBvdmVyZmxvdzogaGlkZGVuO1xufVxuLmJsLXNlYXJjaCB7XG4gIGZsZXg6IDAgMCBhdXRvO1xuICBtYXJnaW46IDRweCAwIDhweDtcbiAgbGFiZWwgeyBkaXNwbGF5OiBibG9jazsgZm9udC1zaXplOiAxMnB4OyBvcGFjaXR5OiAuNzU7IG1hcmdpbi1ib3R0b206IDRweDsgfVxufVxuLmJsLXNlYXJjaC1ib3gge1xuICBkaXNwbGF5OiBmbGV4OyBhbGlnbi1pdGVtczogY2VudGVyOyBnYXA6IDhweDtcbiAgYm9yZGVyOiAxcHggc29saWQgcmdiYSgxMjcsMTI3LDEyNywuNDUpOyBib3JkZXItcmFkaXVzOiA2cHg7IHBhZGRpbmc6IDRweCA4cHg7XG4gIGlucHV0IHsgZmxleDogMTsgYm9yZGVyOiAwOyBvdXRsaW5lOiAwOyBiYWNrZ3JvdW5kOiB0cmFuc3BhcmVudDsgY29sb3I6IGluaGVyaXQ7IGZvbnQ6IGluaGVyaXQ7IHBhZGRpbmc6IDRweCAwOyBtaW4td2lkdGg6IDA7IH1cbiAgbWF0LWljb24geyBvcGFjaXR5OiAuNjsgfVxufVxuLmJsLWNvdW50IHsgZm9udC1zaXplOiAxMnB4OyBvcGFjaXR5OiAuNzsgd2hpdGUtc3BhY2U6IG5vd3JhcDsgfVxuLmJsLWxpc3QgeyBmbGV4OiAxIDEgYXV0bzsgb3ZlcmZsb3cteTogYXV0bzsgbWluLWhlaWdodDogMDsgcGFkZGluZy1yaWdodDogNHB4OyB9XG4uYmwtc2VjdGlvbiB7IG1hcmdpbi1ib3R0b206IDZweDsgfVxuLmJsLXNlY3Rpb24taGVhZCB7XG4gIHBvc2l0aW9uOiBzdGlja3k7IHRvcDogMDsgei1pbmRleDogMTtcbiAgZGlzcGxheTogZmxleDsgYWxpZ24taXRlbXM6IGNlbnRlcjsgZ2FwOiA2cHg7IHdpZHRoOiAxMDAlO1xuICBwYWRkaW5nOiA2cHggNHB4OyBib3JkZXI6IDA7IGN1cnNvcjogcG9pbnRlcjsgdGV4dC1hbGlnbjogbGVmdDtcbiAgYmFja2dyb3VuZDogdmFyKC0tbWF0LWRpYWxvZy1jb250YWluZXItY29sb3IsIHZhcigtLW1kYy1kaWFsb2ctY29udGFpbmVyLWNvbG9yLCAjZmZmKSk7IGNvbG9yOiBpbmhlcml0OyBmb250OiBpbmhlcml0O1xuICBib3JkZXItYm90dG9tOiAxcHggc29saWQgcmdiYSgxMjcsMTI3LDEyNywuMjUpO1xufVxuLmJsLXNlY3Rpb24tdGl0bGUgeyBmb250LXdlaWdodDogNjAwOyB9XG4uYmwtc2VjdGlvbi1jb3VudCB7IGZvbnQtc2l6ZTogMTJweDsgb3BhY2l0eTogLjc7IGJvcmRlcjogMXB4IHNvbGlkIHJnYmEoMTI3LDEyNywxMjcsLjQpOyBib3JkZXItcmFkaXVzOiAxMHB4OyBwYWRkaW5nOiAwIDdweDsgfVxuLmJsLXNlY3Rpb24taWNvbiwgLmJsLWNoZXZyb24geyBmb250LXNpemU6IDIwcHg7IHdpZHRoOiAyMHB4OyBoZWlnaHQ6IDIwcHg7IG9wYWNpdHk6IC44OyB9XG4uYmwtc2VjdGlvbi1oaW50IHsgZm9udC1zaXplOiAxMnB4OyBvcGFjaXR5OiAuNzsgbWFyZ2luOiA0cHggMCA0cHggMzBweDsgfVxuLmJsLXJvdyB7XG4gIGRpc3BsYXk6IGZsZXg7IGFsaWduLWl0ZW1zOiBmbGV4LXN0YXJ0OyBnYXA6IDEwcHg7XG4gIHBhZGRpbmc6IDhweCA2cHggOHB4IDhweDsgYm9yZGVyLXJhZGl1czogNnB4OyBjdXJzb3I6IHBvaW50ZXI7XG4gICY6aG92ZXIgeyBiYWNrZ3JvdW5kOiByZ2JhKDEyNywxMjcsMTI3LC4xMik7IH1cbiAgJi5ibC1yb3ctLWN1cnJlbnQgeyBiYWNrZ3JvdW5kOiByZ2JhKDYzLDgxLDE4MSwuMTApOyBjdXJzb3I6IGRlZmF1bHQ7IH1cbiAgJi5ibC1yb3ctLWludGVybmFsIHsgY3Vyc29yOiBkZWZhdWx0OyBvcGFjaXR5OiAuNzsgfVxuICAmLmJsLXJvdy0tYnVzeSB7IHBvaW50ZXItZXZlbnRzOiBub25lOyBvcGFjaXR5OiAuNjsgfVxufVxuLmJsLWljb24geyBmbGV4OiAwIDAgYXV0bzsgbWFyZ2luLXRvcDogMnB4OyBmb250LXNpemU6IDIwcHg7IHdpZHRoOiAyMHB4OyBoZWlnaHQ6IDIwcHg7IG9wYWNpdHk6IC44OyB9XG4uYmwtbWFpbiB7IGZsZXg6IDEgMSBhdXRvOyBtaW4td2lkdGg6IDA7IH1cbi5ibC1uYW1lIHtcbiAgZm9udC1mYW1pbHk6ICdDYXNjYWRpYSBNb25vJywgQ29uc29sYXMsICdEZWphVnUgU2FucyBNb25vJywgbW9ub3NwYWNlOyBmb250LXNpemU6IDEzcHg7IGxpbmUtaGVpZ2h0OiAxLjM1O1xuICBvdmVyZmxvdy13cmFwOiBhbnl3aGVyZTsgd29yZC1icmVhazogYnJlYWstd29yZDtcbn1cbi5ibC1tZXRhIHsgZGlzcGxheTogZmxleDsgZmxleC13cmFwOiB3cmFwOyBhbGlnbi1pdGVtczogY2VudGVyOyBnYXA6IDZweDsgbWFyZ2luLXRvcDogNHB4OyBmb250LXNpemU6IDEycHg7IH1cbi5ibC10YWcgeyBib3JkZXI6IDFweCBzb2xpZCByZ2JhKDEyNywxMjcsMTI3LC40NSk7IGJvcmRlci1yYWRpdXM6IDEwcHg7IHBhZGRpbmc6IDAgN3B4OyB3aGl0ZS1zcGFjZTogbm93cmFwOyBvcGFjaXR5OiAuODU7IH1cbi5ibC10YWctLWN1cnJlbnQgeyBib3JkZXItY29sb3I6ICMzZjUxYjU7IGNvbG9yOiAjM2Y1MWI1OyBmb250LXdlaWdodDogNjAwOyBvcGFjaXR5OiAxOyB9XG4uYmwtdGFnLS13YXJuIHsgYm9yZGVyLWNvbG9yOiAjYjI2YTAwOyBjb2xvcjogI2IyNmEwMDsgb3BhY2l0eTogMTsgfVxuLmJsLXRhZy0tY29weSB7IGJvcmRlci1jb2xvcjogIzE1NjVjMDsgY29sb3I6ICMxNTY1YzA7IG9wYWNpdHk6IDE7IH1cbi5ibC1kYXRlIHsgb3BhY2l0eTogLjc7IHdoaXRlLXNwYWNlOiBub3dyYXA7IH1cbi5ibC1tZXNzYWdlIHsgb3BhY2l0eTogLjc7IG1pbi13aWR0aDogMDsgb3ZlcmZsb3c6IGhpZGRlbjsgdGV4dC1vdmVyZmxvdzogZWxsaXBzaXM7IHdoaXRlLXNwYWNlOiBub3dyYXA7IG1heC13aWR0aDogMTAwJTsgfVxuLmJsLWdvIHsgZmxleDogMCAwIGF1dG87IGFsaWduLXNlbGY6IGNlbnRlcjsgfVxuOmhvc3QtY29udGV4dCguZGFyay10aGVtZSksIDpob3N0LWNvbnRleHQoLnRoZW1lLWRhcmspIHtcbiAgLmJsLXRhZy0tY3VycmVudCB7IGJvcmRlci1jb2xvcjogIzlmYThkYTsgY29sb3I6ICM5ZmE4ZGE7IH1cbiAgLmJsLXRhZy0td2FybiB7IGJvcmRlci1jb2xvcjogI2ZmYjc0ZDsgY29sb3I6ICNmZmI3NGQ7IH1cbiAgLmJsLXRhZy0tY29weSB7IGJvcmRlci1jb2xvcjogIzY0YjVmNjsgY29sb3I6ICM2NGI1ZjY7IH1cbiAgLmJsLXJvdy0tY3VycmVudCB7IGJhY2tncm91bmQ6IHJnYmEoMTU5LDE2OCwyMTgsLjE0KTsgfVxufVxuLmJsLWN1cnJlbnQge1xuICBmbGV4OiAwIDAgYXV0bzsgZGlzcGxheTogZmxleDsgZmxleC13cmFwOiB3cmFwOyBhbGlnbi1pdGVtczogY2VudGVyOyBnYXA6IDhweDtcbiAgcGFkZGluZzogOHB4IDEwcHg7IG1hcmdpbi1ib3R0b206IDhweDsgYm9yZGVyLXJhZGl1czogNnB4OyBiYWNrZ3JvdW5kOiByZ2JhKDYzLDgxLDE4MSwuMTApO1xuICBtYXQtaWNvbiB7IGNvbG9yOiAjM2Y1MWI1OyB9XG59XG4uYmwtY3VycmVudC1sYWJlbCB7IGZvbnQtc2l6ZTogMTJweDsgb3BhY2l0eTogLjc1OyB9XG4uYmwtY3VycmVudC1uYW1lIHsgZm9udC1mYW1pbHk6ICdDYXNjYWRpYSBNb25vJywgQ29uc29sYXMsICdEZWphVnUgU2FucyBNb25vJywgbW9ub3NwYWNlOyBmb250LXdlaWdodDogNjAwOyBvdmVyZmxvdy13cmFwOiBhbnl3aGVyZTsgfVxuOmhvc3QtY29udGV4dCguZGFyay10aGVtZSkgLmJsLWN1cnJlbnQgeyBiYWNrZ3JvdW5kOiByZ2JhKDE1OSwxNjgsMjE4LC4xNCk7IG1hdC1pY29uIHsgY29sb3I6ICM5ZmE4ZGE7IH0gfVxuIl0sInNvdXJjZVJvb3QiOiIifQ== */"]
    });
  }
}

/***/ }),

/***/ 6634:
/*!******************************************************************!*\
  !*** ./src/app/git/dialogs/git-history-dialog/commit-message.ts ***!
  \******************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "splitCommitMessage": () => (/* binding */ splitCommitMessage)
/* harmony export */ });
/** Le righe finali che git aggiunge per chi ha firmato o collaborato: non sono il racconto del commit. */
const TRAILER = /^(co-authored-by|signed-off-by|reviewed-by|claude-session|change-id):\s/i;
const BULLET = /^\s*[-*•]\s+(.*)$/;
function splitCommitMessage(message) {
  const lines = (message || '').replace(/\r\n?/g, '\n').split('\n');
  let i = 0;
  while (i < lines.length && !lines[i].trim()) i++;
  const title = (lines[i] || '').trim();
  const blocks = [];
  let paragraph = [];
  let list = null;
  const closeParagraph = () => {
    if (paragraph.length) {
      blocks.push({
        text: paragraph.join(' ')
      });
      paragraph = [];
    }
  };
  const closeList = () => {
    if (list) {
      blocks.push({
        points: list
      });
      list = null;
    }
  };
  for (const raw of lines.slice(i + 1)) {
    const line = raw.trimEnd();
    if (!line.trim()) {
      closeParagraph();
      continue;
    } // una riga vuota fra due punti non chiude l'elenco
    if (TRAILER.test(line.trim())) continue;
    const bullet = BULLET.exec(line);
    if (bullet) {
      closeParagraph();
      (list ??= []).push(bullet[1].trim());
    } else if (list && /^\s/.test(line)) {
      // la continuazione di un punto lungo, rientrata sotto il suo testo
      list[list.length - 1] += ' ' + line.trim();
    } else {
      closeList();
      paragraph.push(line.trim());
    }
  }
  closeParagraph();
  closeList();
  return {
    title,
    blocks
  };
}

/***/ }),

/***/ 9497:
/*!********************************************************************************!*\
  !*** ./src/app/git/dialogs/git-history-dialog/git-history-dialog.component.ts ***!
  \********************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "GitHistoryDialogComponent": () => (/* binding */ GitHistoryDialogComponent)
/* harmony export */ });
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! @angular/material/legacy-table */ 6538);
/* harmony import */ var _angular_material_sort__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! @angular/material/sort */ 2197);
/* harmony import */ var _commit_message__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ./commit-message */ 6634);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _services_gitservice_service__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! ../../services/gitservice.service */ 7224);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @ngx-translate/core */ 8699);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_10__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_11__ = __webpack_require__(/*! @angular/material/legacy-progress-spinner */ 7578);
/* harmony import */ var _angular_material_legacy_tooltip__WEBPACK_IMPORTED_MODULE_12__ = __webpack_require__(/*! @angular/material/legacy-tooltip */ 3370);
/* harmony import */ var _components_git_repo_picker_git_repo_picker_component__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! ../../components/git-repo-picker/git-repo-picker.component */ 346);
















const _c0 = ["graphCanvas"];
function GitHistoryDialogComponent_div_5_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 7);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelement"](1, "mat-spinner");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](2, "p");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](4, 1, "GIT_HISTORY.LOADING"));
  }
}
function GitHistoryDialogComponent_div_6_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 8)(1, "mat-icon", 9);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2, "error");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](3, "p");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r1 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](ctx_r1.error);
  }
}
function GitHistoryDialogComponent_div_7_div_12_th_3_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "th", 31);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 1, "GIT_HISTORY.DATE"), " ");
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_4_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "td", 32)(1, "span", 33);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](3, "span", 34);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const commit_r16 = ctx.$implicit;
    const ctx_r6 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](ctx_r6.formatDay(commit_r16.date));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](ctx_r6.formatTime(commit_r16.date));
  }
}
function GitHistoryDialogComponent_div_7_div_12_th_6_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "th", 31);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 1, "GIT_HISTORY.AUTHOR"), " ");
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "td", 35);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const commit_r17 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", commit_r17.author, " ");
  }
}
function GitHistoryDialogComponent_div_7_div_12_th_9_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "th", 36);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 1, "GIT_HISTORY.MESSAGE"), " ");
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_10_mat_icon_6_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "mat-icon", 43);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](1, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2, "merge_type");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("title", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](1, 1, "GIT_HISTORY.MERGE_COMMIT"));
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_10_span_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "span", 44);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](1, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](2, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3, "push_pin");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("matTooltip", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](1, 2, "GITFLOW.PROJECT_IS_HERE_TIP"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"]("", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](5, 4, "GITFLOW.PROJECT_IS_HERE"), " ");
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_10_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "td", 37)(1, "div", 38)(2, "mat-icon", 39);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3, "chevron_right");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](4, "span", 40);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](6, GitHistoryDialogComponent_div_7_div_12_td_10_mat_icon_6_Template, 3, 3, "mat-icon", 41);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](7, GitHistoryDialogComponent_div_7_div_12_td_10_span_7_Template, 6, 6, "span", 42);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const commit_r18 = ctx.$implicit;
    const ctx_r10 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵclassProp"]("open", ctx_r10.expandedHash === commit_r18.hash);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("title", ctx_r10.partsOf(commit_r18).title);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](ctx_r10.partsOf(commit_r18).title);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", commit_r18.isMerge);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r10.isRecordedByProject(commit_r18));
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_12_div_1_ng_container_1_p_1_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 54);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const block_r25 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](block_r25.text);
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_12_div_1_ng_container_1_ul_2_li_1_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const point_r30 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](point_r30);
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_12_div_1_ng_container_1_ul_2_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "ul", 55);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](1, GitHistoryDialogComponent_div_7_div_12_td_12_div_1_ng_container_1_ul_2_li_1_Template, 2, 1, "li", 48);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const block_r25 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngForOf", block_r25.points);
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_12_div_1_ng_container_1_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](1, GitHistoryDialogComponent_div_7_div_12_td_12_div_1_ng_container_1_p_1_Template, 2, 1, "p", 52);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](2, GitHistoryDialogComponent_div_7_div_12_td_12_div_1_ng_container_1_ul_2_Template, 2, 1, "ul", 53);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const block_r25 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", block_r25.text);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", block_r25.points);
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_12_div_1_p_2_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 56);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 1, "GIT_HISTORY.NO_DETAIL"));
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_12_div_1_Template(rf, ctx) {
  if (rf & 1) {
    const _r34 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 47);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](1, GitHistoryDialogComponent_div_7_div_12_td_12_div_1_ng_container_1_Template, 3, 2, "ng-container", 48);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](2, GitHistoryDialogComponent_div_7_div_12_td_12_div_1_p_2_Template, 3, 3, "p", 49);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](3, "div", 50)(4, "code");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](6, "button", 51);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function GitHistoryDialogComponent_div_7_div_12_td_12_div_1_Template_button_click_6_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r34);
      const commit_r21 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]().$implicit;
      const ctx_r32 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](3);
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r32.copyHash(commit_r21.hash, $event));
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](7, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](8, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](9);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()()()();
  }
  if (rf & 2) {
    const commit_r21 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]().$implicit;
    const ctx_r22 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngForOf", ctx_r22.partsOf(commit_r21).blocks);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", !ctx_r22.hasDetail(commit_r21));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](commit_r21.hash);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("matTooltip", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](7, 5, ctx_r22.copiedHash === commit_r21.hash ? "GIT_HISTORY.COPIED" : "GIT_HISTORY.CLICK_TO_COPY"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](ctx_r22.copiedHash === commit_r21.hash ? "done" : "content_copy");
  }
}
function GitHistoryDialogComponent_div_7_div_12_td_12_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "td", 45);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](1, GitHistoryDialogComponent_div_7_div_12_td_12_div_1_Template, 10, 7, "div", 46);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const commit_r21 = ctx.$implicit;
    const ctx_r11 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵattribute"]("colspan", ctx_r11.displayedColumns.length);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r11.expandedHash === commit_r21.hash);
  }
}
function GitHistoryDialogComponent_div_7_div_12_tr_13_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelement"](0, "tr", 57);
  }
}
function GitHistoryDialogComponent_div_7_div_12_tr_14_Template(rf, ctx) {
  if (rf & 1) {
    const _r38 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "tr", 58);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function GitHistoryDialogComponent_div_7_div_12_tr_14_Template_tr_click_0_listener() {
      const restoredCtx = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r38);
      const row_r36 = restoredCtx.$implicit;
      const ctx_r37 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](3);
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r37.toggle(row_r36));
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const row_r36 = ctx.$implicit;
    const ctx_r13 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵclassProp"]("recorded-row", ctx_r13.isRecordedByProject(row_r36))("expanded-row", ctx_r13.expandedHash === row_r36.hash);
  }
}
function GitHistoryDialogComponent_div_7_div_12_tr_15_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelement"](0, "tr", 59);
  }
  if (rf & 2) {
    const row_r39 = ctx.$implicit;
    const ctx_r14 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵclassProp"]("open", ctx_r14.expandedHash === row_r39.hash);
  }
}
function GitHistoryDialogComponent_div_7_div_12_div_16_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 60);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 1, "GIT_HISTORY.NO_COMMITS"), " ");
  }
}
const _c1 = function () {
  return ["detail"];
};
function GitHistoryDialogComponent_div_7_div_12_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 15)(1, "table", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerStart"](2, 17);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](3, GitHistoryDialogComponent_div_7_div_12_th_3_Template, 3, 3, "th", 18);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](4, GitHistoryDialogComponent_div_7_div_12_td_4_Template, 5, 2, "td", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerStart"](5, 20);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](6, GitHistoryDialogComponent_div_7_div_12_th_6_Template, 3, 3, "th", 18);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](7, GitHistoryDialogComponent_div_7_div_12_td_7_Template, 2, 1, "td", 21);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerStart"](8, 22);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](9, GitHistoryDialogComponent_div_7_div_12_th_9_Template, 3, 3, "th", 23);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](10, GitHistoryDialogComponent_div_7_div_12_td_10_Template, 8, 6, "td", 24);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerStart"](11, 25);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](12, GitHistoryDialogComponent_div_7_div_12_td_12_Template, 2, 2, "td", 26);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](13, GitHistoryDialogComponent_div_7_div_12_tr_13_Template, 1, 0, "tr", 27);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](14, GitHistoryDialogComponent_div_7_div_12_tr_14_Template, 1, 4, "tr", 28);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](15, GitHistoryDialogComponent_div_7_div_12_tr_15_Template, 1, 2, "tr", 29);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](16, GitHistoryDialogComponent_div_7_div_12_div_16_Template, 3, 3, "div", 30);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r3 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("dataSource", ctx_r3.dataSource);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](12);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("matHeaderRowDef", ctx_r3.displayedColumns);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("matRowDefColumns", ctx_r3.displayedColumns);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("matRowDefColumns", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpureFunction0"](5, _c1));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r3.commits.length === 0);
  }
}
function GitHistoryDialogComponent_div_7_div_13_div_3_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 60);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 1, "GIT_HISTORY.NO_COMMITS"), " ");
  }
}
function GitHistoryDialogComponent_div_7_div_13_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 61);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelement"](1, "canvas", 62, 63);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](3, GitHistoryDialogComponent_div_7_div_13_div_3_Template, 3, 3, "div", 30);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r4 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r4.commits.length === 0);
  }
}
function GitHistoryDialogComponent_div_7_Template(rf, ctx) {
  if (rf & 1) {
    const _r43 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 10)(1, "div", 11)(2, "button", 12);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function GitHistoryDialogComponent_div_7_Template_button_click_2_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r43);
      const ctx_r42 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r42.switchView("table"));
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](3, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](4, "table_chart");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](6, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](7, "button", 12);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function GitHistoryDialogComponent_div_7_Template_button_click_7_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r43);
      const ctx_r44 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r44.switchView("graph"));
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](8, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](9, "account_tree");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](10);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](11, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](12, GitHistoryDialogComponent_div_7_div_12_Template, 17, 6, "div", 13);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](13, GitHistoryDialogComponent_div_7_div_13_Template, 4, 1, "div", 14);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r2 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("color", ctx_r2.selectedView === "table" ? "primary" : "");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](6, 6, "GIT_HISTORY.TABLE"), " ");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("color", ctx_r2.selectedView === "graph" ? "primary" : "");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](11, 8, "GIT_HISTORY.GRAPH"), " ");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r2.selectedView === "table");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r2.selectedView === "graph");
  }
}
class GitHistoryDialogComponent {
  constructor(dialogRef, data, gitService, translate) {
    this.dialogRef = dialogRef;
    this.data = data;
    this.gitService = gitService;
    this.translate = translate;
    this.isLoading = true;
    this.error = null;
    this.commits = [];
    // Senza la colonna dell'hash (19/11/2026): l'hash sta nel dettaglio del commit, con il tasto per copiarlo.
    this.displayedColumns = ['date', 'author', 'message'];
    /** Il commit aperto sotto la sua riga: uno alla volta, come in un accordion. */
    this.expandedHash = null;
    this.copiedHash = null;
    this.parts = new Map();
    this.selectedView = 'table';
    /** I repository fra cui scegliere, e quello di cui si sta guardando la cronologia. */
    this.repos = [];
    this.activeRepo = null;
    this.dataSource = new _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyTableDataSource([]);
  }
  ngOnInit() {
    this.repos = this.data.repos || [];
    this.activeRepo = this.repos.find(r => r.isRoot) || this.repos[0] || null;
    this.loadCommitHistory();
  }
  /** Il percorso su cui si legge: il repository scelto, o il progetto se non c'è scelta. */
  get activePath() {
    return this.activeRepo?.path || this.data.projectPath;
  }
  selectRepo(repo) {
    this.activeRepo = repo;
    this.loadCommitHistory();
  }
  /**
   * Il commit che il PROGETTO registra per il submodule che si sta guardando. Nella cronologia
   * del submodule segna dove «vuole» il progetto: ciò che sta sopra è più nuovo della versione
   * registrata, ciò che sta sotto è già compreso.
   */
  isRecordedByProject(commit) {
    const recorded = this.activeRepo && !this.activeRepo.isRoot ? this.activeRepo.recordedCommit : null;
    return !!recorded && commit.hash === recorded;
  }
  ngAfterViewInit() {
    this.dataSource.sort = this.sort;
  }
  loadCommitHistory() {
    this.isLoading = true;
    this.error = null;
    this.gitService.getCommitHistory(this.activePath, 100).subscribe({
      next: commits => {
        this.isLoading = false;
        this.commits = commits;
        this.parts = new Map(commits.map(c => [c.hash, (0,_commit_message__WEBPACK_IMPORTED_MODULE_0__.splitCommitMessage)(c.message)]));
        this.expandedHash = null;
        this.dataSource.data = commits;
        // If graph view is selected and we have commits, render the graph
        if (this.selectedView === 'graph' && commits.length > 0) {
          setTimeout(() => this.renderGraph(), 100);
        }
      },
      error: err => {
        this.isLoading = false;
        this.error = this.translate.instant('GIT_HISTORY.LOAD_ERROR');
        console.error('Error loading commit history:', err);
      }
    });
  }
  switchView(view) {
    this.selectedView = view;
    if (view === 'graph' && this.commits.length > 0) {
      setTimeout(() => this.renderGraph(), 100);
    }
  }
  renderGraph() {
    // Basic graph rendering using canvas
    // This is a simplified implementation - you can enhance it with @gitgraph/js
    if (!this.graphCanvas || !this.graphCanvas.nativeElement) {
      return;
    }
    const canvas = this.graphCanvas.nativeElement;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;
    // Set canvas size
    canvas.width = canvas.offsetWidth;
    canvas.height = this.commits.length * 60 + 40;
    // Clear canvas
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    // Draw commits
    const commitHeight = 60;
    const nodeRadius = 6;
    const leftMargin = 20;
    this.commits.forEach((commit, index) => {
      const y = index * commitHeight + 30;
      // Draw line to next commit
      if (index < this.commits.length - 1) {
        ctx.strokeStyle = '#999';
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.moveTo(leftMargin, y);
        ctx.lineTo(leftMargin, y + commitHeight);
        ctx.stroke();
      }
      // Draw commit node
      ctx.fillStyle = commit.isMerge ? '#ff6b6b' : '#4caf50';
      ctx.beginPath();
      ctx.arc(leftMargin, y, nodeRadius, 0, 2 * Math.PI);
      ctx.fill();
      // Draw commit info
      ctx.fillStyle = '#333';
      ctx.font = '12px monospace';
      ctx.fillText(commit.shortHash || commit.hash.substring(0, 7), leftMargin + 20, y - 5);
      ctx.font = '11px sans-serif';
      ctx.fillStyle = '#666';
      const dateStr = new Date(commit.date).toLocaleDateString();
      ctx.fillText(`${dateStr} - ${commit.author}`, leftMargin + 20, y + 8);
      // Truncate message if too long
      const maxMessageWidth = canvas.width - leftMargin - 40;
      let message = this.partsOf(commit).title;
      if (ctx.measureText(message).width > maxMessageWidth) {
        while (ctx.measureText(message + '...').width > maxMessageWidth && message.length > 0) {
          message = message.substring(0, message.length - 1);
        }
        message += '...';
      }
      ctx.fillText(message, leftMargin + 20, y + 20);
    });
  }
  /** Testata, paragrafi e punti del messaggio, calcolati una volta per commit. */
  partsOf(commit) {
    let p = this.parts.get(commit.hash);
    if (!p) {
      p = (0,_commit_message__WEBPACK_IMPORTED_MODULE_0__.splitCommitMessage)(commit.message);
      this.parts.set(commit.hash, p);
    }
    return p;
  }
  hasDetail(commit) {
    return this.partsOf(commit).blocks.length > 0;
  }
  toggle(commit) {
    this.expandedHash = this.expandedHash === commit.hash ? null : commit.hash;
  }
  formatDay(date) {
    const d = typeof date === 'string' ? new Date(date) : date;
    return d.toLocaleDateString();
  }
  formatTime(date) {
    const d = typeof date === 'string' ? new Date(date) : date;
    return d.toLocaleTimeString([], {
      hour: '2-digit',
      minute: '2-digit'
    });
  }
  copyHash(hash, event) {
    event?.stopPropagation();
    navigator.clipboard.writeText(hash).then(() => {
      this.copiedHash = hash;
      setTimeout(() => {
        if (this.copiedHash === hash) this.copiedHash = null;
      }, 1500);
    }, err => console.error('[GitHistory] copia dell\'hash non riuscita:', err));
  }
  onClose() {
    this.dialogRef.close();
  }
  static {
    this.ɵfac = function GitHistoryDialogComponent_Factory(t) {
      return new (t || GitHistoryDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_5__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_5__.MAT_LEGACY_DIALOG_DATA), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_services_gitservice_service__WEBPACK_IMPORTED_MODULE_1__.GITService), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_ngx_translate_core__WEBPACK_IMPORTED_MODULE_6__.TranslateService));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdefineComponent"]({
      type: GitHistoryDialogComponent,
      selectors: [["app-git-history-dialog"]],
      viewQuery: function GitHistoryDialogComponent_Query(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵviewQuery"](_c0, 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵviewQuery"](_angular_material_sort__WEBPACK_IMPORTED_MODULE_7__.MatSort, 5);
        }
        if (rf & 2) {
          let _t;
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵqueryRefresh"](_t = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵloadQuery"]()) && (ctx.graphCanvas = _t.first);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵqueryRefresh"](_t = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵloadQuery"]()) && (ctx.sort = _t.first);
        }
      },
      decls: 12,
      vars: 13,
      consts: [["mat-dialog-title", ""], [3, "repos", "selected", "disabled", "selectedChange"], ["class", "loading-container", 4, "ngIf"], ["class", "error-container", 4, "ngIf"], ["class", "history-content", 4, "ngIf"], ["align", "end"], ["mat-button", "", 3, "click"], [1, "loading-container"], [1, "error-container"], ["color", "warn"], [1, "history-content"], [1, "view-toggle"], ["mat-button", "", 3, "color", "click"], ["class", "table-container", 4, "ngIf"], ["class", "graph-container", 4, "ngIf"], [1, "table-container"], ["mat-table", "", "matSort", "", "multiTemplateDataRows", "", 1, "commit-table", 3, "dataSource"], ["matColumnDef", "date"], ["mat-header-cell", "", "mat-sort-header", "", 4, "matHeaderCellDef"], ["mat-cell", "", "class", "date-cell", 4, "matCellDef"], ["matColumnDef", "author"], ["mat-cell", "", "class", "author-cell", 4, "matCellDef"], ["matColumnDef", "message"], ["mat-header-cell", "", 4, "matHeaderCellDef"], ["mat-cell", "", "class", "message-cell", 4, "matCellDef"], ["matColumnDef", "detail"], ["mat-cell", "", "class", "detail-cell", 4, "matCellDef"], ["mat-header-row", "", 4, "matHeaderRowDef"], ["mat-row", "", "class", "commit-row", 3, "recorded-row", "expanded-row", "click", 4, "matRowDef", "matRowDefColumns"], ["mat-row", "", "class", "detail-row", 3, "open", 4, "matRowDef", "matRowDefColumns"], ["class", "no-commits", 4, "ngIf"], ["mat-header-cell", "", "mat-sort-header", ""], ["mat-cell", "", 1, "date-cell"], [1, "date-day"], [1, "date-time"], ["mat-cell", "", 1, "author-cell"], ["mat-header-cell", ""], ["mat-cell", "", 1, "message-cell"], [1, "message-line"], [1, "expand-icon"], [1, "message-title", 3, "title"], ["class", "merge-icon", 3, "title", 4, "ngIf"], ["class", "recorded-here", 3, "matTooltip", 4, "ngIf"], [1, "merge-icon", 3, "title"], [1, "recorded-here", 3, "matTooltip"], ["mat-cell", "", 1, "detail-cell"], ["class", "commit-detail", 4, "ngIf"], [1, "commit-detail"], [4, "ngFor", "ngForOf"], ["class", "detail-empty", 4, "ngIf"], [1, "detail-hash"], ["mat-icon-button", "", 3, "matTooltip", "click"], ["class", "detail-paragraph", 4, "ngIf"], ["class", "detail-points", 4, "ngIf"], [1, "detail-paragraph"], [1, "detail-points"], [1, "detail-empty"], ["mat-header-row", ""], ["mat-row", "", 1, "commit-row", 3, "click"], ["mat-row", "", 1, "detail-row"], [1, "no-commits"], [1, "graph-container"], [1, "graph-canvas"], ["graphCanvas", ""]],
      template: function GitHistoryDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "h2", 0);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](3, "mat-dialog-content")(4, "app-git-repo-picker", 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("selectedChange", function GitHistoryDialogComponent_Template_app_git_repo_picker_selectedChange_4_listener($event) {
            return ctx.selectRepo($event);
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](5, GitHistoryDialogComponent_div_5_Template, 5, 3, "div", 2);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](6, GitHistoryDialogComponent_div_6_Template, 5, 1, "div", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](7, GitHistoryDialogComponent_div_7_Template, 14, 10, "div", 4);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](8, "mat-dialog-actions", 5)(9, "button", 6);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function GitHistoryDialogComponent_Template_button_click_9_listener() {
            return ctx.onClose();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](10);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](11, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate2"]("", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 9, "GIT_HISTORY.TITLE"), " ", ctx.data.projectName ? "- " + ctx.data.projectName : "", "");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("repos", ctx.repos)("selected", ctx.activeRepo)("disabled", ctx.isLoading);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.isLoading);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.error && !ctx.isLoading);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", !ctx.isLoading && !ctx.error);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](11, 11, "COMMON.CLOSE"));
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_8__.NgForOf, _angular_common__WEBPACK_IMPORTED_MODULE_8__.NgIf, _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_9__.MatLegacyButton, _angular_material_icon__WEBPACK_IMPORTED_MODULE_10__.MatIcon, _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_11__.MatLegacyProgressSpinner, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_5__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_5__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_5__.MatLegacyDialogActions, _angular_material_legacy_tooltip__WEBPACK_IMPORTED_MODULE_12__.MatLegacyTooltip, _angular_material_sort__WEBPACK_IMPORTED_MODULE_7__.MatSort, _angular_material_sort__WEBPACK_IMPORTED_MODULE_7__.MatSortHeader, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyTable, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyHeaderCellDef, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyHeaderRowDef, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyColumnDef, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyCellDef, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyRowDef, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyHeaderCell, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyCell, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyHeaderRow, _angular_material_legacy_table__WEBPACK_IMPORTED_MODULE_4__.MatLegacyRow, _components_git_repo_picker_git_repo_picker_component__WEBPACK_IMPORTED_MODULE_2__.GitRepoPickerComponent, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_6__.TranslatePipe],
      styles: [".loading-container[_ngcontent-%COMP%] {\n  display: flex;\n  flex-direction: column;\n  align-items: center;\n  justify-content: center;\n  padding: 40px;\n}\n\n.error-container[_ngcontent-%COMP%] {\n  display: flex;\n  flex-direction: column;\n  align-items: center;\n  justify-content: center;\n  padding: 40px;\n  color: #f44336;\n}\n.error-container[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 48px;\n  height: 48px;\n  width: 48px;\n  margin-bottom: 16px;\n}\n\n.history-content[_ngcontent-%COMP%] {\n  min-width: 800px;\n  max-height: 600px;\n  overflow: auto;\n}\n\n.view-toggle[_ngcontent-%COMP%] {\n  display: flex;\n  gap: 8px;\n  margin-bottom: 16px;\n  padding: 8px;\n  border-bottom: 1px solid #e0e0e0;\n}\n\n.table-container[_ngcontent-%COMP%] {\n  overflow: auto;\n  max-height: 500px;\n}\n\n.commit-table[_ngcontent-%COMP%] {\n  width: 100%;\n}\n.commit-table[_ngcontent-%COMP%]   .date-cell[_ngcontent-%COMP%] {\n  white-space: nowrap;\n  font-size: 0.9em;\n  width: 1%;\n  padding-right: 20px;\n}\n.commit-table[_ngcontent-%COMP%]   .date-cell[_ngcontent-%COMP%]   .date-day[_ngcontent-%COMP%], .commit-table[_ngcontent-%COMP%]   .date-cell[_ngcontent-%COMP%]   .date-time[_ngcontent-%COMP%] {\n  display: block;\n  line-height: 1.3;\n}\n.commit-table[_ngcontent-%COMP%]   .date-cell[_ngcontent-%COMP%]   .date-time[_ngcontent-%COMP%] {\n  color: var(--mde-text-secondary);\n  font-size: 0.92em;\n}\n.commit-table[_ngcontent-%COMP%]   .author-cell[_ngcontent-%COMP%] {\n  font-weight: 500;\n  white-space: nowrap;\n  width: 1%;\n  padding-right: 20px;\n}\n.commit-table[_ngcontent-%COMP%]   .message-cell[_ngcontent-%COMP%] {\n  max-width: 0;\n}\n.commit-table[_ngcontent-%COMP%]   .message-cell[_ngcontent-%COMP%]   .message-line[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 4px;\n  min-width: 0;\n}\n.commit-table[_ngcontent-%COMP%]   .message-cell[_ngcontent-%COMP%]   .message-title[_ngcontent-%COMP%] {\n  flex: 1;\n  min-width: 0;\n  overflow: hidden;\n  text-overflow: ellipsis;\n  white-space: nowrap;\n}\n.commit-table[_ngcontent-%COMP%]   .message-cell[_ngcontent-%COMP%]   .expand-icon[_ngcontent-%COMP%] {\n  flex: none;\n  font-size: 20px;\n  width: 20px;\n  height: 20px;\n  color: var(--mde-text-hint);\n  transition: transform 0.15s ease;\n}\n.commit-table[_ngcontent-%COMP%]   .message-cell[_ngcontent-%COMP%]   .expand-icon.open[_ngcontent-%COMP%] {\n  transform: rotate(90deg);\n  color: var(--mde-accent-primary);\n}\n.commit-table[_ngcontent-%COMP%]   .message-cell[_ngcontent-%COMP%]   .merge-icon[_ngcontent-%COMP%] {\n  flex: none;\n  font-size: 16px;\n  width: 16px;\n  height: 16px;\n  margin-left: 4px;\n  color: #ff6b6b;\n}\n.commit-table[_ngcontent-%COMP%]   tr.commit-row[_ngcontent-%COMP%] {\n  cursor: pointer;\n}\n.commit-table[_ngcontent-%COMP%]   tr.commit-row[_ngcontent-%COMP%]:hover {\n  background-color: var(--mde-hover-overlay);\n}\n.commit-table[_ngcontent-%COMP%]   tr.commit-row.expanded-row[_ngcontent-%COMP%]   td[_ngcontent-%COMP%] {\n  border-bottom-color: transparent;\n}\n.commit-table[_ngcontent-%COMP%]   tr.detail-row[_ngcontent-%COMP%] {\n  height: 0;\n}\n.commit-table[_ngcontent-%COMP%]   tr.detail-row[_ngcontent-%COMP%]:not(.open)   td[_ngcontent-%COMP%] {\n  padding: 0;\n  border-bottom-width: 0;\n}\n.commit-table[_ngcontent-%COMP%]   .detail-cell[_ngcontent-%COMP%] {\n  padding: 0 16px 0 40px;\n}\n.commit-table[_ngcontent-%COMP%]   .commit-detail[_ngcontent-%COMP%] {\n  padding: 2px 0 12px;\n  color: var(--mde-text-primary);\n  line-height: 1.5;\n}\n.commit-table[_ngcontent-%COMP%]   .commit-detail[_ngcontent-%COMP%]   .detail-paragraph[_ngcontent-%COMP%] {\n  margin: 0 0 6px;\n}\n.commit-table[_ngcontent-%COMP%]   .commit-detail[_ngcontent-%COMP%]   .detail-points[_ngcontent-%COMP%] {\n  margin: 0 0 6px;\n  padding-left: 20px;\n}\n.commit-table[_ngcontent-%COMP%]   .commit-detail[_ngcontent-%COMP%]   .detail-points[_ngcontent-%COMP%]   li[_ngcontent-%COMP%] {\n  margin: 2px 0;\n}\n.commit-table[_ngcontent-%COMP%]   .commit-detail[_ngcontent-%COMP%]   .detail-empty[_ngcontent-%COMP%] {\n  margin: 0 0 6px;\n  color: var(--mde-text-secondary);\n  font-style: italic;\n}\n.commit-table[_ngcontent-%COMP%]   .commit-detail[_ngcontent-%COMP%]   .detail-hash[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 2px;\n}\n.commit-table[_ngcontent-%COMP%]   .commit-detail[_ngcontent-%COMP%]   .detail-hash[_ngcontent-%COMP%]   code[_ngcontent-%COMP%] {\n  font-size: 0.82em;\n  color: var(--mde-text-secondary);\n  -webkit-user-select: all;\n          user-select: all;\n}\n.commit-table[_ngcontent-%COMP%]   .commit-detail[_ngcontent-%COMP%]   .detail-hash[_ngcontent-%COMP%]   button[_ngcontent-%COMP%] {\n  transform: scale(0.8);\n}\n\n.graph-container[_ngcontent-%COMP%] {\n  overflow: auto;\n  max-height: 500px;\n  padding: 16px;\n  background-color: #fafafa;\n  border-radius: 4px;\n}\n\n.graph-canvas[_ngcontent-%COMP%] {\n  width: 100%;\n  min-height: 400px;\n  background-color: white;\n  border: 1px solid #e0e0e0;\n  border-radius: 4px;\n}\n\n.no-commits[_ngcontent-%COMP%] {\n  text-align: center;\n  padding: 40px;\n  color: #666;\n  font-style: italic;\n}\n\nmat-dialog-content[_ngcontent-%COMP%] {\n  padding: 0 24px;\n}\n\nmat-dialog-actions[_ngcontent-%COMP%] {\n  padding: 16px 24px;\n}\n\n.commit-table[_ngcontent-%COMP%]   .recorded-here[_ngcontent-%COMP%] {\n  display: inline-flex;\n  align-items: center;\n  gap: 2px;\n  margin-left: 8px;\n  padding: 1px 7px 1px 4px;\n  border-radius: 9px;\n  font-family: inherit;\n  font-size: 10.5px;\n  white-space: nowrap;\n  background: var(--mde-bg-tertiary);\n  color: var(--mde-accent-secondary);\n}\n.commit-table[_ngcontent-%COMP%]   .recorded-here[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 13px;\n  width: 13px;\n  height: 13px;\n}\n\n.commit-table[_ngcontent-%COMP%]   tr.recorded-row[_ngcontent-%COMP%] {\n  background: var(--mde-bg-hover);\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvZ2l0L2RpYWxvZ3MvZ2l0LWhpc3RvcnktZGlhbG9nL2dpdC1oaXN0b3J5LWRpYWxvZy5jb21wb25lbnQuc2NzcyJdLCJuYW1lcyI6W10sIm1hcHBpbmdzIjoiQUFBQTtFQUNFLGFBQUE7RUFDQSxzQkFBQTtFQUNBLG1CQUFBO0VBQ0EsdUJBQUE7RUFDQSxhQUFBO0FBQ0Y7O0FBRUE7RUFDRSxhQUFBO0VBQ0Esc0JBQUE7RUFDQSxtQkFBQTtFQUNBLHVCQUFBO0VBQ0EsYUFBQTtFQUNBLGNBQUE7QUFDRjtBQUNFO0VBQ0UsZUFBQTtFQUNBLFlBQUE7RUFDQSxXQUFBO0VBQ0EsbUJBQUE7QUFDSjs7QUFHQTtFQUNFLGdCQUFBO0VBQ0EsaUJBQUE7RUFDQSxjQUFBO0FBQUY7O0FBR0E7RUFDRSxhQUFBO0VBQ0EsUUFBQTtFQUNBLG1CQUFBO0VBQ0EsWUFBQTtFQUNBLGdDQUFBO0FBQUY7O0FBR0E7RUFDRSxjQUFBO0VBQ0EsaUJBQUE7QUFBRjs7QUFHQTtFQUNFLFdBQUE7QUFBRjtBQUVFO0VBQ0UsbUJBQUE7RUFDQSxnQkFBQTtFQUNBLFNBQUE7RUFDQSxtQkFBQTtBQUFKO0FBQ0k7RUFBd0IsY0FBQTtFQUFnQixnQkFBQTtBQUc1QztBQUZJO0VBQWEsZ0NBQUE7RUFBa0MsaUJBQUE7QUFNbkQ7QUFIRTtFQUNFLGdCQUFBO0VBQ0EsbUJBQUE7RUFDQSxTQUFBO0VBQ0EsbUJBQUE7QUFLSjtBQUZFO0VBQ0UsWUFBQTtBQUlKO0FBSEk7RUFBZ0IsYUFBQTtFQUFlLG1CQUFBO0VBQXFCLFFBQUE7RUFBVSxZQUFBO0FBU2xFO0FBUkk7RUFBaUIsT0FBQTtFQUFTLFlBQUE7RUFBYyxnQkFBQTtFQUFrQix1QkFBQTtFQUF5QixtQkFBQTtBQWV2RjtBQWRJO0VBQWUsVUFBQTtFQUFZLGVBQUE7RUFBaUIsV0FBQTtFQUFhLFlBQUE7RUFBYywyQkFBQTtFQUE2QixnQ0FBQTtBQXNCeEc7QUFyQkk7RUFBb0Isd0JBQUE7RUFBMEIsZ0NBQUE7QUF5QmxEO0FBeEJJO0VBQWMsVUFBQTtFQUFZLGVBQUE7RUFBaUIsV0FBQTtFQUFhLFlBQUE7RUFBYyxnQkFBQTtFQUFrQixjQUFBO0FBZ0M1RjtBQTdCRTtFQUFnQixlQUFBO0FBZ0NsQjtBQS9CRTtFQUFzQiwwQ0FBQTtBQWtDeEI7QUFqQ0U7RUFBZ0MsZ0NBQUE7QUFvQ2xDO0FBakNFO0VBQWdCLFNBQUE7QUFvQ2xCO0FBbkNFO0VBQThCLFVBQUE7RUFBWSxzQkFBQTtBQXVDNUM7QUF0Q0U7RUFBZSxzQkFBQTtBQXlDakI7QUF2Q0U7RUFDRSxtQkFBQTtFQUNBLDhCQUFBO0VBQ0EsZ0JBQUE7QUF5Q0o7QUF4Q0k7RUFBb0IsZUFBQTtBQTJDeEI7QUExQ0k7RUFBaUIsZUFBQTtFQUFpQixrQkFBQTtBQThDdEM7QUE5QzBEO0VBQUssYUFBQTtBQWlEL0Q7QUFoREk7RUFBZ0IsZUFBQTtFQUFpQixnQ0FBQTtFQUFrQyxrQkFBQTtBQXFEdkU7QUFwREk7RUFDRSxhQUFBO0VBQWUsbUJBQUE7RUFBcUIsUUFBQTtBQXdEMUM7QUF2RE07RUFBTyxpQkFBQTtFQUFtQixnQ0FBQTtFQUFrQyx3QkFBQTtVQUFBLGdCQUFBO0FBNERsRTtBQTNETTtFQUFTLHFCQUFBO0FBOERmOztBQXpEQTtFQUNFLGNBQUE7RUFDQSxpQkFBQTtFQUNBLGFBQUE7RUFDQSx5QkFBQTtFQUNBLGtCQUFBO0FBNERGOztBQXpEQTtFQUNFLFdBQUE7RUFDQSxpQkFBQTtFQUNBLHVCQUFBO0VBQ0EseUJBQUE7RUFDQSxrQkFBQTtBQTRERjs7QUF6REE7RUFDRSxrQkFBQTtFQUNBLGFBQUE7RUFDQSxXQUFBO0VBQ0Esa0JBQUE7QUE0REY7O0FBekRBO0VBQ0UsZUFBQTtBQTRERjs7QUF6REE7RUFDRSxrQkFBQTtBQTRERjs7QUF6REE7RUFDRSxvQkFBQTtFQUNBLG1CQUFBO0VBQ0EsUUFBQTtFQUNBLGdCQUFBO0VBQ0Esd0JBQUE7RUFDQSxrQkFBQTtFQUNBLG9CQUFBO0VBQ0EsaUJBQUE7RUFDQSxtQkFBQTtFQUNBLGtDQUFBO0VBQ0Esa0NBQUE7QUE0REY7QUExREU7RUFBVyxlQUFBO0VBQWlCLFdBQUE7RUFBYSxZQUFBO0FBK0QzQzs7QUE1REE7RUFDRSwrQkFBQTtBQStERiIsInNvdXJjZXNDb250ZW50IjpbIi5sb2FkaW5nLWNvbnRhaW5lciB7XG4gIGRpc3BsYXk6IGZsZXg7XG4gIGZsZXgtZGlyZWN0aW9uOiBjb2x1bW47XG4gIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gIGp1c3RpZnktY29udGVudDogY2VudGVyO1xuICBwYWRkaW5nOiA0MHB4O1xufVxuXG4uZXJyb3ItY29udGFpbmVyIHtcbiAgZGlzcGxheTogZmxleDtcbiAgZmxleC1kaXJlY3Rpb246IGNvbHVtbjtcbiAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAganVzdGlmeS1jb250ZW50OiBjZW50ZXI7XG4gIHBhZGRpbmc6IDQwcHg7XG4gIGNvbG9yOiAjZjQ0MzM2O1xuXG4gIG1hdC1pY29uIHtcbiAgICBmb250LXNpemU6IDQ4cHg7XG4gICAgaGVpZ2h0OiA0OHB4O1xuICAgIHdpZHRoOiA0OHB4O1xuICAgIG1hcmdpbi1ib3R0b206IDE2cHg7XG4gIH1cbn1cblxuLmhpc3RvcnktY29udGVudCB7XG4gIG1pbi13aWR0aDogODAwcHg7XG4gIG1heC1oZWlnaHQ6IDYwMHB4O1xuICBvdmVyZmxvdzogYXV0bztcbn1cblxuLnZpZXctdG9nZ2xlIHtcbiAgZGlzcGxheTogZmxleDtcbiAgZ2FwOiA4cHg7XG4gIG1hcmdpbi1ib3R0b206IDE2cHg7XG4gIHBhZGRpbmc6IDhweDtcbiAgYm9yZGVyLWJvdHRvbTogMXB4IHNvbGlkICNlMGUwZTA7XG59XG5cbi50YWJsZS1jb250YWluZXIge1xuICBvdmVyZmxvdzogYXV0bztcbiAgbWF4LWhlaWdodDogNTAwcHg7XG59XG5cbi5jb21taXQtdGFibGUge1xuICB3aWR0aDogMTAwJTtcblxuICAuZGF0ZS1jZWxsIHtcbiAgICB3aGl0ZS1zcGFjZTogbm93cmFwO1xuICAgIGZvbnQtc2l6ZTogMC45ZW07XG4gICAgd2lkdGg6IDElO1xuICAgIHBhZGRpbmctcmlnaHQ6IDIwcHg7XG4gICAgLmRhdGUtZGF5LCAuZGF0ZS10aW1lIHsgZGlzcGxheTogYmxvY2s7IGxpbmUtaGVpZ2h0OiAxLjM7IH1cbiAgICAuZGF0ZS10aW1lIHsgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7IGZvbnQtc2l6ZTogMC45MmVtOyB9XG4gIH1cblxuICAuYXV0aG9yLWNlbGwge1xuICAgIGZvbnQtd2VpZ2h0OiA1MDA7XG4gICAgd2hpdGUtc3BhY2U6IG5vd3JhcDtcbiAgICB3aWR0aDogMSU7XG4gICAgcGFkZGluZy1yaWdodDogMjBweDtcbiAgfVxuXG4gIC5tZXNzYWdlLWNlbGwge1xuICAgIG1heC13aWR0aDogMDsgLy8gbGEgY29sb25uYSBwcmVuZGUgbG8gc3BhemlvIGNoZSByZXN0YSwgZSBsYSB0ZXN0YXRhIGx1bmdhIGZpbmlzY2UgY29uIMOCwqvDosKAwqbDgsK7XG4gICAgLm1lc3NhZ2UtbGluZSB7IGRpc3BsYXk6IGZsZXg7IGFsaWduLWl0ZW1zOiBjZW50ZXI7IGdhcDogNHB4OyBtaW4td2lkdGg6IDA7IH1cbiAgICAubWVzc2FnZS10aXRsZSB7IGZsZXg6IDE7IG1pbi13aWR0aDogMDsgb3ZlcmZsb3c6IGhpZGRlbjsgdGV4dC1vdmVyZmxvdzogZWxsaXBzaXM7IHdoaXRlLXNwYWNlOiBub3dyYXA7IH1cbiAgICAuZXhwYW5kLWljb24geyBmbGV4OiBub25lOyBmb250LXNpemU6IDIwcHg7IHdpZHRoOiAyMHB4OyBoZWlnaHQ6IDIwcHg7IGNvbG9yOiB2YXIoLS1tZGUtdGV4dC1oaW50KTsgdHJhbnNpdGlvbjogdHJhbnNmb3JtIDAuMTVzIGVhc2U7IH1cbiAgICAuZXhwYW5kLWljb24ub3BlbiB7IHRyYW5zZm9ybTogcm90YXRlKDkwZGVnKTsgY29sb3I6IHZhcigtLW1kZS1hY2NlbnQtcHJpbWFyeSk7IH1cbiAgICAubWVyZ2UtaWNvbiB7IGZsZXg6IG5vbmU7IGZvbnQtc2l6ZTogMTZweDsgd2lkdGg6IDE2cHg7IGhlaWdodDogMTZweDsgbWFyZ2luLWxlZnQ6IDRweDsgY29sb3I6ICNmZjZiNmI7IH1cbiAgfVxuXG4gIHRyLmNvbW1pdC1yb3cgeyBjdXJzb3I6IHBvaW50ZXI7IH1cbiAgdHIuY29tbWl0LXJvdzpob3ZlciB7IGJhY2tncm91bmQtY29sb3I6IHZhcigtLW1kZS1ob3Zlci1vdmVybGF5KTsgfVxuICB0ci5jb21taXQtcm93LmV4cGFuZGVkLXJvdyB0ZCB7IGJvcmRlci1ib3R0b20tY29sb3I6IHRyYW5zcGFyZW50OyB9XG5cbiAgLy8gTGEgcmlnYSBkZWwgZGV0dGFnbGlvIGVzaXN0ZSBwZXIgb2duaSBjb21taXQ6IGNoaXVzYSBub24gaGEgYWx0ZXp6YSBuw4PCqSBib3Jkby5cbiAgdHIuZGV0YWlsLXJvdyB7IGhlaWdodDogMDsgfVxuICB0ci5kZXRhaWwtcm93Om5vdCgub3BlbikgdGQgeyBwYWRkaW5nOiAwOyBib3JkZXItYm90dG9tLXdpZHRoOiAwOyB9XG4gIC5kZXRhaWwtY2VsbCB7IHBhZGRpbmc6IDAgMTZweCAwIDQwcHg7IH1cblxuICAuY29tbWl0LWRldGFpbCB7XG4gICAgcGFkZGluZzogMnB4IDAgMTJweDtcbiAgICBjb2xvcjogdmFyKC0tbWRlLXRleHQtcHJpbWFyeSk7XG4gICAgbGluZS1oZWlnaHQ6IDEuNTtcbiAgICAuZGV0YWlsLXBhcmFncmFwaCB7IG1hcmdpbjogMCAwIDZweDsgfVxuICAgIC5kZXRhaWwtcG9pbnRzIHsgbWFyZ2luOiAwIDAgNnB4OyBwYWRkaW5nLWxlZnQ6IDIwcHg7IGxpIHsgbWFyZ2luOiAycHggMDsgfSB9XG4gICAgLmRldGFpbC1lbXB0eSB7IG1hcmdpbjogMCAwIDZweDsgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7IGZvbnQtc3R5bGU6IGl0YWxpYzsgfVxuICAgIC5kZXRhaWwtaGFzaCB7XG4gICAgICBkaXNwbGF5OiBmbGV4OyBhbGlnbi1pdGVtczogY2VudGVyOyBnYXA6IDJweDtcbiAgICAgIGNvZGUgeyBmb250LXNpemU6IDAuODJlbTsgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7IHVzZXItc2VsZWN0OiBhbGw7IH1cbiAgICAgIGJ1dHRvbiB7IHRyYW5zZm9ybTogc2NhbGUoMC44KTsgfVxuICAgIH1cbiAgfVxufVxuXG4uZ3JhcGgtY29udGFpbmVyIHtcbiAgb3ZlcmZsb3c6IGF1dG87XG4gIG1heC1oZWlnaHQ6IDUwMHB4O1xuICBwYWRkaW5nOiAxNnB4O1xuICBiYWNrZ3JvdW5kLWNvbG9yOiAjZmFmYWZhO1xuICBib3JkZXItcmFkaXVzOiA0cHg7XG59XG5cbi5ncmFwaC1jYW52YXMge1xuICB3aWR0aDogMTAwJTtcbiAgbWluLWhlaWdodDogNDAwcHg7XG4gIGJhY2tncm91bmQtY29sb3I6IHdoaXRlO1xuICBib3JkZXI6IDFweCBzb2xpZCAjZTBlMGUwO1xuICBib3JkZXItcmFkaXVzOiA0cHg7XG59XG5cbi5uby1jb21taXRzIHtcbiAgdGV4dC1hbGlnbjogY2VudGVyO1xuICBwYWRkaW5nOiA0MHB4O1xuICBjb2xvcjogIzY2NjtcbiAgZm9udC1zdHlsZTogaXRhbGljO1xufVxuXG5tYXQtZGlhbG9nLWNvbnRlbnQge1xuICBwYWRkaW5nOiAwIDI0cHg7XG59XG5cbm1hdC1kaWFsb2ctYWN0aW9ucyB7XG4gIHBhZGRpbmc6IDE2cHggMjRweDtcbn1cbi8vIElsIGNvbW1pdCBjaGUgaWwgcHJvZ2V0dG8gcmVnaXN0cmEgcGVyIGlsIHN1Ym1vZHVsZTogbmVsbGEgc3VhIGNyb25vbG9naWEgc2kgdmVkZSBkb3ZlIHN0YS5cbi5jb21taXQtdGFibGUgLnJlY29yZGVkLWhlcmUge1xuICBkaXNwbGF5OiBpbmxpbmUtZmxleDtcbiAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAgZ2FwOiAycHg7XG4gIG1hcmdpbi1sZWZ0OiA4cHg7XG4gIHBhZGRpbmc6IDFweCA3cHggMXB4IDRweDtcbiAgYm9yZGVyLXJhZGl1czogOXB4O1xuICBmb250LWZhbWlseTogaW5oZXJpdDtcbiAgZm9udC1zaXplOiAxMC41cHg7XG4gIHdoaXRlLXNwYWNlOiBub3dyYXA7XG4gIGJhY2tncm91bmQ6IHZhcigtLW1kZS1iZy10ZXJ0aWFyeSk7XG4gIGNvbG9yOiB2YXIoLS1tZGUtYWNjZW50LXNlY29uZGFyeSk7XG5cbiAgbWF0LWljb24geyBmb250LXNpemU6IDEzcHg7IHdpZHRoOiAxM3B4OyBoZWlnaHQ6IDEzcHg7IH1cbn1cblxuLmNvbW1pdC10YWJsZSB0ci5yZWNvcmRlZC1yb3cge1xuICBiYWNrZ3JvdW5kOiB2YXIoLS1tZGUtYmctaG92ZXIpO1xufVxuIl0sInNvdXJjZVJvb3QiOiIifQ== */"]
    });
  }
}

/***/ }),

/***/ 5855:
/*!*********************************************************************************!*\
  !*** ./src/app/git/dialogs/git-init-wizard/git-init-wizard-dialog.component.ts ***!
  \*********************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "GitInitWizardDialogComponent": () => (/* binding */ GitInitWizardDialogComponent)
/* harmony export */ });
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _models_git_init_models__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ../../models/git-init.models */ 3601);
/* harmony import */ var _git_setup_remote_generic_dialog_git_setup_remote_generic_dialog_component__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! ../git-setup-remote-generic-dialog/git-setup-remote-generic-dialog.component */ 8995);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _services_gitservice_service__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! ../../services/gitservice.service */ 7224);
/* harmony import */ var _angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! @angular/material/legacy-snack-bar */ 7402);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @ngx-translate/core */ 8699);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_legacy_core__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! @angular/material/legacy-core */ 7090);
/* harmony import */ var _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! @angular/material/legacy-form-field */ 1204);
/* harmony import */ var _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_10__ = __webpack_require__(/*! @angular/material/legacy-input */ 2044);
/* harmony import */ var _angular_material_legacy_select__WEBPACK_IMPORTED_MODULE_11__ = __webpack_require__(/*! @angular/material/legacy-select */ 6002);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_12__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_13__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_14__ = __webpack_require__(/*! @angular/material/legacy-progress-spinner */ 7578);
/* harmony import */ var _angular_forms__WEBPACK_IMPORTED_MODULE_15__ = __webpack_require__(/*! @angular/forms */ 2508);

















function GitInitWizardDialogComponent_div_6_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 6);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelement"](1, "mat-spinner", 7);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](2, "p", 8);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](4, 1, "GIT_INIT.INITIALIZING"));
  }
}
function GitInitWizardDialogComponent_div_7_mat_option_27_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "mat-option", 21);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const template_r6 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("value", template_r6.value);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", template_r6.label, " ");
  }
}
function GitInitWizardDialogComponent_div_7_Template(rf, ctx) {
  if (rf & 1) {
    const _r8 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div")(1, "p", 9);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](4, "mat-form-field", 10)(5, "mat-label");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](6);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](7, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](8, "input", 11);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("ngModelChange", function GitInitWizardDialogComponent_div_7_Template_input_ngModelChange_8_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r8);
      const ctx_r7 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r7.repositoryPath = $event);
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](9, "mat-icon", 12);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](10, "folder");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](11, "mat-form-field", 10)(12, "mat-label");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](13);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](14, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](15, "input", 13);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("ngModelChange", function GitInitWizardDialogComponent_div_7_Template_input_ngModelChange_15_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r8);
      const ctx_r9 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r9.initialBranch = $event);
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](16, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](17, "mat-icon", 12);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](18, "account_tree");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](19, "mat-hint");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](20);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](21, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](22, "mat-form-field", 10)(23, "mat-label");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](24);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](25, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](26, "mat-select", 14);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("ngModelChange", function GitInitWizardDialogComponent_div_7_Template_mat_select_ngModelChange_26_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r8);
      const ctx_r10 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r10.gitignoreTemplate = $event);
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](27, GitInitWizardDialogComponent_div_7_mat_option_27_Template, 2, 2, "mat-option", 15);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](28, "mat-icon", 12);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](29, "description");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](30, "mat-hint");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](31);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](32, "div", 16)(33, "div", 17)(34, "mat-icon", 18);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](35, "info");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](36, "strong", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](37);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](38, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](39, "ul", 20)(40, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](41);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](42, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](43, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](44);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](45, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](46, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](47);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](48, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](49, "strong");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](50);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()()()()();
  }
  if (rf & 2) {
    const ctx_r1 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](3, 17, "GIT_INIT.DESCRIPTION"), " ");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](7, 19, "GIT_INIT.REPO_PATH"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngModel", ctx_r1.repositoryPath);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](14, 21, "GIT_INIT.BRANCH_NAME"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngModel", ctx_r1.initialBranch)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](16, 23, "GIT_INIT.BRANCH_PLACEHOLDER"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](21, 25, "GIT_INIT.BRANCH_HINT"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](25, 27, "GIT_INIT.GITIGNORE_TEMPLATE"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngModel", ctx_r1.gitignoreTemplate);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngForOf", ctx_r1.gitignoreTemplates);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](ctx_r1.getSelectedTemplateDescription());
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](6);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](38, 29, "GIT_INIT.WILL_BE_CREATED"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](42, 31, "GIT_INIT.GIT_FOLDER"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate2"]("", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](45, 33, "GIT_INIT.GITIGNORE_FILE"), " (", ctx_r1.gitignoreTemplate, " template)");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"]("", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](48, 35, "GIT_INIT.INITIAL_BRANCH"), " ");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](ctx_r1.initialBranch);
  }
}
function GitInitWizardDialogComponent_div_8_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div")(1, "div", 22)(2, "mat-icon", 23);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3, "check_circle");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](4, "h3", 24);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](6, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](7, "p", 25);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](8);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](9, "div", 26)(10, "div", 17)(11, "mat-icon", 27);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](12, "info");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](13, "strong");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](14);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](15, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](16, "p", 28);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](17);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](18, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()()()();
  }
  if (rf & 2) {
    const ctx_r2 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](6, 4, "GIT_INIT.SUCCESS_TITLE"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](ctx_r2.initMessage);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](6);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](15, 6, "GIT_INIT.NEXT_STEP"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](18, 8, "GIT_INIT.NEXT_STEP_DESC"), " ");
  }
}
function GitInitWizardDialogComponent_div_10_Template(rf, ctx) {
  if (rf & 1) {
    const _r12 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 29)(1, "button", 30);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function GitInitWizardDialogComponent_div_10_Template_button_click_1_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r12);
      const ctx_r11 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r11.cancel());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](4, "button", 31);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function GitInitWizardDialogComponent_div_10_Template_button_click_4_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r12);
      const ctx_r13 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r13.initializeGit());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](5, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](6, "add_circle");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](7);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](8, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r3 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("disabled", ctx_r3.isLoading);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](3, 4, "COMMON.CANCEL"), " ");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("disabled", ctx_r3.isLoading);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](8, 6, "GIT_INIT.INITIALIZE_BTN"), " ");
  }
}
function GitInitWizardDialogComponent_div_11_Template(rf, ctx) {
  if (rf & 1) {
    const _r15 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 29)(1, "button", 32);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function GitInitWizardDialogComponent_div_11_Template_button_click_1_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r15);
      const ctx_r14 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r14.skipRemoteSetup());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](2, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3, "skip_next");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](6, "button", 33);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function GitInitWizardDialogComponent_div_11_Template_button_click_6_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r15);
      const ctx_r16 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r16.setupRemote());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](7, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](8, "cloud_upload");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](9);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](10, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](5, 2, "GIT_INIT.SKIP_FOR_NOW"), " ");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](10, 4, "GIT_INIT.SETUP_REMOTE"), " ");
  }
}
class GitInitWizardDialogComponent {
  constructor(dialogRef, data, gitService, snackBar, dialog, translate) {
    this.dialogRef = dialogRef;
    this.data = data;
    this.gitService = gitService;
    this.snackBar = snackBar;
    this.dialog = dialog;
    this.translate = translate;
    // Wizard state
    this.currentStep = 0;
    this.isLoading = false;
    this.initialBranch = 'main';
    this.gitignoreTemplate = 'mdexplorer';
    this.gitignoreTemplates = _models_git_init_models__WEBPACK_IMPORTED_MODULE_0__.GITIGNORE_TEMPLATES;
    // Results
    this.initSuccess = false;
    this.initMessage = '';
    this.repositoryPath = data.repositoryPath;
  }
  ngOnInit() {
    console.log('[GitInitWizard] Initialized for path:', this.repositoryPath);
  }
  /**
   * Initialize Git repository (Step 1)
   */
  initializeGit() {
    if (!this.repositoryPath) {
      this.snackBar.open(this.translate.instant('GIT_INIT.PATH_REQUIRED'), 'OK', {
        duration: 3000,
        verticalPosition: 'top'
      });
      return;
    }
    this.isLoading = true;
    const request = {
      repositoryPath: this.repositoryPath,
      initialBranch: this.initialBranch,
      gitignoreTemplate: this.gitignoreTemplate
    };
    console.log('[GitInitWizard] Initializing Git repository:', request);
    this.gitService.initRepository(request).subscribe(response => {
      this.isLoading = false;
      if (response.success) {
        this.initSuccess = true;
        this.initMessage = response.message;
        console.log('[GitInitWizard] ✅ Git repository initialized successfully');
        this.snackBar.open(this.translate.instant('GIT_INIT.INIT_SUCCESS'), 'OK', {
          duration: 3000,
          verticalPosition: 'top',
          panelClass: ['success-snackbar']
        });
        // Move to step 2 (Remote Setup)
        this.currentStep = 1;
      } else {
        console.error('[GitInitWizard] ❌ Initialization failed:', response.message);
        this.snackBar.open(this.translate.instant('GIT_INIT.INIT_FAILED', {
          error: response.message
        }), 'OK', {
          duration: 5000,
          verticalPosition: 'top',
          panelClass: ['error-snackbar']
        });
      }
    }, error => {
      this.isLoading = false;
      console.error('[GitInitWizard] ❌ Error initializing repository:', error);
      const errorMessage = error?.error?.message || error?.message || 'Unknown error';
      this.snackBar.open(this.translate.instant('COMMON.ERROR') + ': ' + errorMessage, 'OK', {
        duration: 5000,
        verticalPosition: 'top',
        panelClass: ['error-snackbar']
      });
    });
  }
  /**
   * Open remote setup dialog (Step 2)
   */
  setupRemote() {
    const projectName = this.repositoryPath.split(/[/\\]/).pop() || 'repository';
    const remoteDialogRef = this.dialog.open(_git_setup_remote_generic_dialog_git_setup_remote_generic_dialog_component__WEBPACK_IMPORTED_MODULE_1__.GitSetupRemoteGenericDialogComponent, {
      width: '650px',
      data: {
        projectPath: this.repositoryPath,
        projectName: projectName
      }
    });
    remoteDialogRef.afterClosed().subscribe(result => {
      if (result) {
        console.log('[GitInitWizard] Remote setup completed');
        // Close wizard after successful remote setup
        this.dialogRef.close(true);
      }
    });
  }
  /**
   * Skip remote setup and close wizard
   */
  skipRemoteSetup() {
    console.log('[GitInitWizard] Skipping remote setup');
    this.dialogRef.close(true);
  }
  /**
   * Cancel wizard
   */
  cancel() {
    this.dialogRef.close(false);
  }
  /**
   * Get selected template description
   */
  getSelectedTemplateDescription() {
    const template = this.gitignoreTemplates.find(t => t.value === this.gitignoreTemplate);
    return template ? template.description : '';
  }
  static {
    this.ɵfac = function GitInitWizardDialogComponent_Factory(t) {
      return new (t || GitInitWizardDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MAT_LEGACY_DIALOG_DATA), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_services_gitservice_service__WEBPACK_IMPORTED_MODULE_2__.GITService), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_5__.MatLegacySnackBar), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialog), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_ngx_translate_core__WEBPACK_IMPORTED_MODULE_6__.TranslateService));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdefineComponent"]({
      type: GitInitWizardDialogComponent,
      selectors: [["app-git-init-wizard-dialog"]],
      decls: 12,
      vars: 8,
      consts: [["mat-dialog-title", ""], [2, "vertical-align", "middle"], ["style", "text-align: center; padding: 40px;", 4, "ngIf"], [4, "ngIf"], ["align", "end"], ["style", "display: flex; gap: 8px; width: 100%; justify-content: flex-end;", 4, "ngIf"], [2, "text-align", "center", "padding", "40px"], ["diameter", "50", 2, "margin", "0 auto"], [1, "wizard-hint-text", 2, "margin-top", "20px"], [1, "wizard-hint-text", 2, "margin-bottom", "20px"], ["appearance", "outline", 2, "width", "100%", "margin-bottom", "16px"], ["matInput", "", "readonly", "", 3, "ngModel", "ngModelChange"], ["matSuffix", ""], ["matInput", "", 3, "ngModel", "placeholder", "ngModelChange"], [3, "ngModel", "ngModelChange"], [3, "value", 4, "ngFor", "ngForOf"], [1, "template-preview-box", 2, "padding", "12px", "border-radius", "4px", "margin-bottom", "16px"], [2, "display", "flex", "align-items", "center", "gap", "8px", "margin-bottom", "8px"], [1, "preview-info-icon", 2, "font-size", "20px"], [1, "preview-title"], [1, "preview-list", 2, "margin", "0", "padding-left", "24px"], [3, "value"], [2, "text-align", "center", "padding", "20px"], [1, "success-icon", 2, "font-size", "64px", "width", "64px", "height", "64px"], [1, "success-title", 2, "margin", "16px 0 8px 0"], [1, "wizard-hint-text", 2, "margin-bottom", "24px"], [1, "next-step-box", 2, "padding", "16px", "border-radius", "4px", "text-align", "left"], [1, "next-step-icon"], [1, "wizard-hint-text", 2, "margin", "0"], [2, "display", "flex", "gap", "8px", "width", "100%", "justify-content", "flex-end"], ["mat-button", "", 3, "disabled", "click"], ["mat-raised-button", "", "color", "primary", 3, "disabled", "click"], ["mat-button", "", 3, "click"], ["mat-raised-button", "", "color", "primary", 3, "click"]],
      template: function GitInitWizardDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "h2", 0)(1, "mat-icon", 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2, "settings");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](4, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](5, "mat-dialog-content");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](6, GitInitWizardDialogComponent_div_6_Template, 5, 3, "div", 2);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](7, GitInitWizardDialogComponent_div_7_Template, 51, 37, "div", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](8, GitInitWizardDialogComponent_div_8_Template, 19, 10, "div", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](9, "mat-dialog-actions", 4);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](10, GitInitWizardDialogComponent_div_10_Template, 9, 8, "div", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](11, GitInitWizardDialogComponent_div_11_Template, 11, 6, "div", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](4, 6, "GIT_INIT.TITLE"), "\n");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.isLoading);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", !ctx.isLoading && ctx.currentStep === 0);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", !ctx.isLoading && ctx.currentStep === 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.currentStep === 0);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.currentStep === 1);
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_7__.NgForOf, _angular_common__WEBPACK_IMPORTED_MODULE_7__.NgIf, _angular_material_legacy_core__WEBPACK_IMPORTED_MODULE_8__.MatLegacyOption, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_9__.MatLegacyFormField, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_9__.MatLegacyHint, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_9__.MatLegacyLabel, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_9__.MatLegacySuffix, _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_10__.MatLegacyInput, _angular_material_legacy_select__WEBPACK_IMPORTED_MODULE_11__.MatLegacySelect, _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_12__.MatLegacyButton, _angular_material_icon__WEBPACK_IMPORTED_MODULE_13__.MatIcon, _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_14__.MatLegacyProgressSpinner, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogActions, _angular_forms__WEBPACK_IMPORTED_MODULE_15__.DefaultValueAccessor, _angular_forms__WEBPACK_IMPORTED_MODULE_15__.NgControlStatus, _angular_forms__WEBPACK_IMPORTED_MODULE_15__.NgModel, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_6__.TranslatePipe],
      styles: ["mat-dialog-content[_ngcontent-%COMP%] {\n  min-height: 300px;\n  max-height: 70vh;\n  padding: 24px;\n}\n\nmat-form-field[_ngcontent-%COMP%] {\n  width: 100%;\n}\n\n.success-snackbar[_ngcontent-%COMP%] {\n  background-color: #4caf50 !important;\n  color: white !important;\n}\n\n.error-snackbar[_ngcontent-%COMP%] {\n  background-color: #f44336 !important;\n  color: white !important;\n}\n\nmat-icon[_ngcontent-%COMP%] {\n  vertical-align: middle;\n}\n\n.wizard-hint-text[_ngcontent-%COMP%] {\n  color: var(--mde-text-secondary);\n}\n\n.template-preview-box[_ngcontent-%COMP%] {\n  background: var(--mde-bg-tertiary);\n}\n\n.preview-info-icon[_ngcontent-%COMP%] {\n  color: var(--mde-icon-color);\n}\n\n.preview-title[_ngcontent-%COMP%] {\n  color: var(--mde-text-primary);\n}\n\n.preview-list[_ngcontent-%COMP%] {\n  color: var(--mde-text-secondary);\n}\n\n.success-icon[_ngcontent-%COMP%], .success-title[_ngcontent-%COMP%] {\n  color: var(--mde-success-fg);\n}\n\n.next-step-box[_ngcontent-%COMP%] {\n  background: var(--mde-accent-light);\n  border-left: 4px solid var(--mde-accent-primary);\n}\n\n.next-step-icon[_ngcontent-%COMP%] {\n  color: var(--mde-icon-accent-blue);\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvZ2l0L2RpYWxvZ3MvZ2l0LWluaXQtd2l6YXJkL2dpdC1pbml0LXdpemFyZC1kaWFsb2cuY29tcG9uZW50LnNjc3MiXSwibmFtZXMiOltdLCJtYXBwaW5ncyI6IkFBQUE7RUFDRSxpQkFBQTtFQUNBLGdCQUFBO0VBQ0EsYUFBQTtBQUNGOztBQUVBO0VBQ0UsV0FBQTtBQUNGOztBQUVBO0VBQ0Usb0NBQUE7RUFDQSx1QkFBQTtBQUNGOztBQUVBO0VBQ0Usb0NBQUE7RUFDQSx1QkFBQTtBQUNGOztBQUVBO0VBQ0Usc0JBQUE7QUFDRjs7QUFHQTtFQUNFLGdDQUFBO0FBQUY7O0FBR0E7RUFDRSxrQ0FBQTtBQUFGOztBQUdBO0VBQ0UsNEJBQUE7QUFBRjs7QUFHQTtFQUNFLDhCQUFBO0FBQUY7O0FBR0E7RUFDRSxnQ0FBQTtBQUFGOztBQUdBOztFQUVFLDRCQUFBO0FBQUY7O0FBR0E7RUFDRSxtQ0FBQTtFQUNBLGdEQUFBO0FBQUY7O0FBR0E7RUFDRSxrQ0FBQTtBQUFGIiwic291cmNlc0NvbnRlbnQiOlsibWF0LWRpYWxvZy1jb250ZW50IHtcbiAgbWluLWhlaWdodDogMzAwcHg7XG4gIG1heC1oZWlnaHQ6IDcwdmg7XG4gIHBhZGRpbmc6IDI0cHg7XG59XG5cbm1hdC1mb3JtLWZpZWxkIHtcbiAgd2lkdGg6IDEwMCU7XG59XG5cbi5zdWNjZXNzLXNuYWNrYmFyIHtcbiAgYmFja2dyb3VuZC1jb2xvcjogIzRjYWY1MCAhaW1wb3J0YW50O1xuICBjb2xvcjogd2hpdGUgIWltcG9ydGFudDtcbn1cblxuLmVycm9yLXNuYWNrYmFyIHtcbiAgYmFja2dyb3VuZC1jb2xvcjogI2Y0NDMzNiAhaW1wb3J0YW50O1xuICBjb2xvcjogd2hpdGUgIWltcG9ydGFudDtcbn1cblxubWF0LWljb24ge1xuICB2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO1xufVxuXG4vLyBDbGFzc2kgcGVyIGkgY29sb3JpIHNwb3N0YXRpIGRhZ2xpIHN0aWxpIGlubGluZSBkZWwgdGVtcGxhdGVcbi53aXphcmQtaGludC10ZXh0IHtcbiAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7XG59XG5cbi50ZW1wbGF0ZS1wcmV2aWV3LWJveCB7XG4gIGJhY2tncm91bmQ6IHZhcigtLW1kZS1iZy10ZXJ0aWFyeSk7XG59XG5cbi5wcmV2aWV3LWluZm8taWNvbiB7XG4gIGNvbG9yOiB2YXIoLS1tZGUtaWNvbi1jb2xvcik7XG59XG5cbi5wcmV2aWV3LXRpdGxlIHtcbiAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXByaW1hcnkpO1xufVxuXG4ucHJldmlldy1saXN0IHtcbiAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7XG59XG5cbi5zdWNjZXNzLWljb24sXG4uc3VjY2Vzcy10aXRsZSB7XG4gIGNvbG9yOiB2YXIoLS1tZGUtc3VjY2Vzcy1mZyk7XG59XG5cbi5uZXh0LXN0ZXAtYm94IHtcbiAgYmFja2dyb3VuZDogdmFyKC0tbWRlLWFjY2VudC1saWdodCk7XG4gIGJvcmRlci1sZWZ0OiA0cHggc29saWQgdmFyKC0tbWRlLWFjY2VudC1wcmltYXJ5KTtcbn1cblxuLm5leHQtc3RlcC1pY29uIHtcbiAgY29sb3I6IHZhcigtLW1kZS1pY29uLWFjY2VudC1ibHVlKTtcbn1cbiJdLCJzb3VyY2VSb290IjoiIn0= */"]
    });
  }
}

/***/ }),

/***/ 8995:
/*!**********************************************************************************************************!*\
  !*** ./src/app/git/dialogs/git-setup-remote-generic-dialog/git-setup-remote-generic-dialog.component.ts ***!
  \**********************************************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "GitSetupRemoteGenericDialogComponent": () => (/* binding */ GitSetupRemoteGenericDialogComponent)
/* harmony export */ });
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _models_remote_setup_models__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ../../models/remote-setup.models */ 3204);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _services_gitservice_service__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! ../../services/gitservice.service */ 7224);
/* harmony import */ var _angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! @angular/material/legacy-snack-bar */ 7402);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! @ngx-translate/core */ 8699);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_legacy_checkbox__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! @angular/material/legacy-checkbox */ 8469);
/* harmony import */ var _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! @angular/material/legacy-form-field */ 1204);
/* harmony import */ var _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! @angular/material/legacy-input */ 2044);
/* harmony import */ var _angular_material_expansion__WEBPACK_IMPORTED_MODULE_10__ = __webpack_require__(/*! @angular/material/expansion */ 7591);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_11__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_12__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_13__ = __webpack_require__(/*! @angular/material/legacy-progress-spinner */ 7578);
/* harmony import */ var _angular_forms__WEBPACK_IMPORTED_MODULE_14__ = __webpack_require__(/*! @angular/forms */ 2508);
















function GitSetupRemoteGenericDialogComponent_mat_icon_17_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "mat-icon", 13);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](1, "link");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
  }
}
function GitSetupRemoteGenericDialogComponent_mat_spinner_18_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelement"](0, "mat-spinner", 33);
  }
}
function GitSetupRemoteGenericDialogComponent_mat_icon_19_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "mat-icon", 34);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](1, "check_circle");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
  }
}
function GitSetupRemoteGenericDialogComponent_mat_icon_20_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "mat-icon", 35);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](1, "error");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
  }
}
function GitSetupRemoteGenericDialogComponent_div_24_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "div", 36)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](5, "strong");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](6);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](7, " / ");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](8, "strong");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](9);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()()();
  }
  if (rf & 2) {
    const provider_r12 = ctx.ngIf;
    const ctx_r4 = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵstyleProp"]("color", provider_r12.color);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](provider_r12.icon);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate2"]("", provider_r12.name, " \u00B7 ", ctx_r4.urlInfo.host, " \u00B7 ");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](ctx_r4.urlInfo.owner);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](ctx_r4.urlInfo.repoName);
  }
}
function GitSetupRemoteGenericDialogComponent_div_36_button_4_Template(rf, ctx) {
  if (rf & 1) {
    const _r16 = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "button", 40);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("click", function GitSetupRemoteGenericDialogComponent_div_36_button_4_Template_button_click_0_listener() {
      const restoredCtx = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵrestoreView"](_r16);
      const account_r14 = restoredCtx.$implicit;
      const ctx_r15 = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵnextContext"](2);
      return _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵresetView"](ctx_r15.useAccount(account_r14));
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](2, "person");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const account_r14 = ctx.$implicit;
    const ctx_r13 = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵclassProp"]("selected", account_r14 === ctx_r13.accountUsername);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("disabled", ctx_r13.isSetting);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate1"]("", account_r14, " ");
  }
}
function GitSetupRemoteGenericDialogComponent_div_36_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "div", 37)(1, "span", 38);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](4, GitSetupRemoteGenericDialogComponent_div_36_button_4_Template, 4, 4, "button", 39);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r5 = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](3, 2, "GIT_REMOTE.KNOWN_ACCOUNTS"));
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngForOf", ctx_r5.knownAccounts);
  }
}
function GitSetupRemoteGenericDialogComponent_mat_spinner_42_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelement"](0, "mat-spinner", 41);
  }
}
function GitSetupRemoteGenericDialogComponent_mat_icon_43_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](1, "wifi_tethering");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
  }
}
function GitSetupRemoteGenericDialogComponent_div_47_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "div", 42)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](2, "check_circle");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](5, 1, "GIT_REMOTE.REMOTE_REACHABLE"));
  }
}
function GitSetupRemoteGenericDialogComponent_div_48_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "div", 43)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](2, "error");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r9 = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](ctx_r9.error);
  }
}
function GitSetupRemoteGenericDialogComponent_div_49_p_3_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "p", 46)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](2, "vpn_key");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const hint_r18 = ctx.ngIf;
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](5, 1, hint_r18));
  }
}
function GitSetupRemoteGenericDialogComponent_div_49_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "div", 44)(1, "pre");
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](3, GitSetupRemoteGenericDialogComponent_div_49_p_3_Template, 6, 3, "p", 45);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r10 = _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](ctx_r10.gitError);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx_r10.loginHintKey());
  }
}
function GitSetupRemoteGenericDialogComponent_mat_spinner_104_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelement"](0, "mat-spinner", 47);
  }
}
/**
 * «Collega a un repository remoto». Una sola maschera per GitHub, GitLab, Bitbucket e i
 * server aziendali: incolli l'URL, MdExplorer ricava host, proprietario e nome, ti propone
 * gli account git che il credential manager conosce già per quell'host (con più account
 * sullo stesso host git deve saperlo) e fa il primo push. Nessuna credenziale passa di qui:
 * se serve un login lo fa il git di sistema col suo credential manager, e se manca una
 * credenziale l'errore di git compare qui sotto, così com'è, con un'indicazione su cosa fare.
 *
 * L'account NON è il proprietario letto nell'URL: può essere un'organizzazione, e Git
 * Credential Manager salva il login sotto il login reale e lo cerca con quello esatto. Con un
 * account sbagliato git chiedeva il login a ogni operazione (08/10/2026).
 */
class GitSetupRemoteGenericDialogComponent {
  constructor(dialogRef, data, gitService, snackBar, translate) {
    this.dialogRef = dialogRef;
    this.data = data;
    this.gitService = gitService;
    this.snackBar = snackBar;
    this.translate = translate;
    this.remoteUrl = '';
    this.accountUsername = '';
    this.remoteName = 'origin';
    this.pushAfterAdd = true;
    this.isParsing = false;
    this.isChecking = false;
    this.isSetting = false;
    /** Errore della maschera (URL non valido, campi mancanti). */
    this.error = null;
    /** Lo stderr di git così com'è, quando il push o la verifica falliscono. */
    this.gitError = null;
    this.urlInfo = null;
    this.checkResult = null;
    /** Gli account che git conosce già per l'host dell'URL: un array piatto, pronto per l'`*ngFor`. */
    this.knownAccounts = [];
    this.providerInfo = _models_remote_setup_models__WEBPACK_IMPORTED_MODULE_0__.PROVIDER_INFO;
    this.accountTouched = false;
    this.parseTimer = null;
  }
  ngOnInit() {
    if (this.data?.prefilledRemoteUrl) {
      this.remoteUrl = this.data.prefilledRemoteUrl;
      this.parseUrl();
    }
  }
  /** L'URL cambia: dopo una breve pausa lo facciamo leggere al backend. */
  onUrlChange() {
    this.error = null;
    this.gitError = null;
    this.checkResult = null;
    if (this.parseTimer) {
      clearTimeout(this.parseTimer);
    }
    if (!this.remoteUrl || this.remoteUrl.trim().length < 10) {
      this.urlInfo = null;
      return;
    }
    this.parseTimer = setTimeout(() => this.parseUrl(), 300);
  }
  parseUrl() {
    this.isParsing = true;
    this.gitService.parseRemoteUrl(this.remoteUrl.trim()).subscribe({
      next: result => {
        this.urlInfo = result;
        this.isParsing = false;
        if (!result.isValid) {
          this.error = result.error || this.translate.instant('GIT_REMOTE.URL_INVALID');
          return;
        }
        // L'account lo si propone da ciò che git conosce già, mai dal proprietario nell'URL.
        if (result.protocol === 'https') {
          this.loadKnownAccounts();
        } else {
          this.knownAccounts = [];
        }
      },
      error: err => {
        console.error('Error parsing URL:', err);
        this.isParsing = false;
        this.urlInfo = null;
      }
    });
  }
  /** Gli account che il credential manager di git conosce per questo host: uno solo = proposto. */
  loadKnownAccounts() {
    const forUrl = this.remoteUrl.trim();
    this.gitService.knownAccounts(forUrl).subscribe(known => {
      if (this.remoteUrl.trim() !== forUrl) {
        return;
      } // l'URL è cambiato nel frattempo
      this.knownAccounts = known.accounts || [];
      if (!this.accountTouched && this.knownAccounts.length === 1) {
        this.accountUsername = this.knownAccounts[0];
      }
    });
  }
  useAccount(account) {
    this.accountUsername = account;
    this.accountTouched = true;
  }
  onAccountChange() {
    this.accountTouched = true;
  }
  /** `git ls-remote` con la credenziale che git ha già: dice se il remoto risponde, senza scrivere niente. */
  checkRemote() {
    if (!this.remoteUrl || !this.urlInfo?.isValid) {
      return;
    }
    this.isChecking = true;
    this.gitError = null;
    this.checkResult = null;
    this.gitService.validateRemoteUrl(this.remoteUrl.trim()).subscribe({
      next: result => {
        this.isChecking = false;
        this.checkResult = result;
        if (!result.isReachable) {
          this.gitError = result.error || this.translate.instant('GIT_REMOTE.REMOTE_NOT_REACHABLE');
        }
      },
      error: err => {
        this.isChecking = false;
        this.gitError = err?.message || this.translate.instant('GIT_REMOTE.REMOTE_NOT_REACHABLE');
      }
    });
  }
  getProviderInfo() {
    if (!this.urlInfo?.provider) {
      return null;
    }
    return this.providerInfo[this.urlInfo.provider] || this.providerInfo['generic'];
  }
  isFormValid() {
    return !!this.remoteUrl && !!this.urlInfo?.isValid && !this.isParsing;
  }
  /**
   * L'indicazione da dare quando git non ha una credenziale: su Windows la chiede il Git
   * Credential Manager al primo push; su Linux e Mac un push dal terminale, una volta.
   */
  loginHintKey() {
    const e = (this.gitError || '').toLowerCase();
    if (e.includes('could not read') || e.includes('terminal prompts') || e.includes('authentication failed') || e.includes('401') || e.includes('403')) {
      return 'GIT_REMOTE.LOGIN_HINT';
    }
    return null;
  }
  onCancel() {
    this.dialogRef.close(false);
  }
  onSetup() {
    if (!this.isFormValid()) {
      this.error = this.translate.instant('GIT_REMOTE.URL_INVALID');
      return;
    }
    this.isSetting = true;
    this.error = null;
    this.gitError = null;
    this.gitService.setupRemoteGeneric({
      repositoryPath: this.data.projectPath,
      remoteUrl: this.remoteUrl.trim(),
      remoteName: this.remoteName || 'origin',
      accountUsername: this.accountUsername?.trim() || undefined,
      pushAfterAdd: this.pushAfterAdd === true
    }).subscribe({
      next: response => {
        this.isSetting = false;
        if (response.success) {
          // Se il backend ha corretto l'account, il messaggio lo dice: va letto, quindi resta di più.
          const corrected = !!response.accountUsername && response.accountUsername !== (this.accountUsername?.trim() || '');
          this.snackBar.open(response.message || this.translate.instant('GIT_REMOTE.REMOTE_SUCCESS'), 'OK', {
            duration: corrected ? 12000 : 5000,
            verticalPosition: 'top'
          });
          this.dialogRef.close(true);
        } else {
          // Il remote può essere stato scritto anche se il push è fallito: lo diciamo, e
          // mostriamo l'errore di git così com'è.
          this.error = response.message || this.translate.instant('GIT_REMOTE.REMOTE_ERROR');
          this.gitError = response.error || null;
        }
      },
      error: err => {
        this.isSetting = false;
        this.error = this.translate.instant('GIT_REMOTE.REMOTE_ERROR');
        this.gitError = err?.error?.error || err?.message || null;
        console.error('Error setting up remote:', err);
      }
    });
  }
  static {
    this.ɵfac = function GitSetupRemoteGenericDialogComponent_Factory(t) {
      return new (t || GitSetupRemoteGenericDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_3__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_3__.MAT_LEGACY_DIALOG_DATA), _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_services_gitservice_service__WEBPACK_IMPORTED_MODULE_1__.GITService), _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_4__.MatLegacySnackBar), _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdirectiveInject"](_ngx_translate_core__WEBPACK_IMPORTED_MODULE_5__.TranslateService));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdefineComponent"]({
      type: GitSetupRemoteGenericDialogComponent,
      selectors: [["app-git-setup-remote-generic-dialog"]],
      decls: 108,
      vars: 102,
      consts: [["mat-dialog-title", ""], [1, "setup-form"], [1, "instructions"], ["for", "remote-url", 1, "field-label"], ["appearance", "outline", 1, "full-width"], ["matInput", "", "id", "remote-url", 3, "ngModel", "placeholder", "disabled", "ngModelChange"], ["matSuffix", "", 4, "ngIf"], ["matSuffix", "", "diameter", "20", 4, "ngIf"], ["matSuffix", "", "class", "suffix-icon-valid", 4, "ngIf"], ["matSuffix", "", "class", "suffix-icon-invalid", 4, "ngIf"], ["class", "provider-badge", 4, "ngIf"], ["for", "account-username", 1, "field-label"], ["matInput", "", "id", "account-username", 3, "ngModel", "placeholder", "disabled", "ngModelChange"], ["matSuffix", ""], ["class", "known-accounts", 4, "ngIf"], [1, "options"], [3, "ngModel", "disabled", "ngModelChange"], ["mat-stroked-button", "", "color", "primary", 1, "validate-button", 3, "disabled", "click"], ["diameter", "18", "style", "display: inline-block; margin-right: 8px;", 4, "ngIf"], [4, "ngIf"], ["class", "validation-result success", 4, "ngIf"], ["class", "error-message", 4, "ngIf"], ["class", "git-error", 4, "ngIf"], [1, "advanced-panel"], [1, "advanced-content"], ["for", "remote-name", 1, "field-label"], ["matInput", "", "id", "remote-name", 3, "ngModel", "placeholder", "disabled", "ngModelChange"], [1, "help-panel"], [1, "help-content"], ["align", "end"], ["mat-button", "", 3, "disabled", "click"], ["mat-raised-button", "", "color", "primary", 3, "disabled", "click"], ["diameter", "20", "style", "display: inline-block; margin-right: 8px;", 4, "ngIf"], ["matSuffix", "", "diameter", "20"], ["matSuffix", "", 1, "suffix-icon-valid"], ["matSuffix", "", 1, "suffix-icon-invalid"], [1, "provider-badge"], [1, "known-accounts"], [1, "known-accounts-label"], ["mat-stroked-button", "", "type", "button", 3, "selected", "disabled", "click", 4, "ngFor", "ngForOf"], ["mat-stroked-button", "", "type", "button", 3, "disabled", "click"], ["diameter", "18", 2, "display", "inline-block", "margin-right", "8px"], [1, "validation-result", "success"], [1, "error-message"], [1, "git-error"], ["class", "login-hint", 4, "ngIf"], [1, "login-hint"], ["diameter", "20", 2, "display", "inline-block", "margin-right", "8px"]],
      template: function GitSetupRemoteGenericDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](0, "h2", 0);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](2, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](3, "mat-dialog-content")(4, "div", 1)(5, "div", 2)(6, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](7, "info");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](8, "p");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](9);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](10, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](11, "label", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](12);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](13, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](14, "mat-form-field", 4)(15, "input", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("ngModelChange", function GitSetupRemoteGenericDialogComponent_Template_input_ngModelChange_15_listener($event) {
            return ctx.remoteUrl = $event;
          })("ngModelChange", function GitSetupRemoteGenericDialogComponent_Template_input_ngModelChange_15_listener() {
            return ctx.onUrlChange();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](16, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](17, GitSetupRemoteGenericDialogComponent_mat_icon_17_Template, 2, 0, "mat-icon", 6);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](18, GitSetupRemoteGenericDialogComponent_mat_spinner_18_Template, 1, 0, "mat-spinner", 7);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](19, GitSetupRemoteGenericDialogComponent_mat_icon_19_Template, 2, 0, "mat-icon", 8);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](20, GitSetupRemoteGenericDialogComponent_mat_icon_20_Template, 2, 0, "mat-icon", 9);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](21, "mat-hint");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](22);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](23, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](24, GitSetupRemoteGenericDialogComponent_div_24_Template, 10, 7, "div", 10);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](25, "label", 11);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](26);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](27, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](28, "mat-form-field", 4)(29, "input", 12);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("ngModelChange", function GitSetupRemoteGenericDialogComponent_Template_input_ngModelChange_29_listener($event) {
            return ctx.accountUsername = $event;
          })("ngModelChange", function GitSetupRemoteGenericDialogComponent_Template_input_ngModelChange_29_listener() {
            return ctx.onAccountChange();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](30, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](31, "mat-icon", 13);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](32, "person");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](33, "mat-hint");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](34);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](35, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](36, GitSetupRemoteGenericDialogComponent_div_36_Template, 5, 4, "div", 14);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](37, "div", 15)(38, "mat-checkbox", 16);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("ngModelChange", function GitSetupRemoteGenericDialogComponent_Template_mat_checkbox_ngModelChange_38_listener($event) {
            return ctx.pushAfterAdd = $event;
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](39);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](40, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](41, "button", 17);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("click", function GitSetupRemoteGenericDialogComponent_Template_button_click_41_listener() {
            return ctx.checkRemote();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](42, GitSetupRemoteGenericDialogComponent_mat_spinner_42_Template, 1, 0, "mat-spinner", 18);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](43, GitSetupRemoteGenericDialogComponent_mat_icon_43_Template, 2, 0, "mat-icon", 19);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](44);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](45, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](46, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](47, GitSetupRemoteGenericDialogComponent_div_47_Template, 6, 3, "div", 20);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](48, GitSetupRemoteGenericDialogComponent_div_48_Template, 5, 1, "div", 21);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](49, GitSetupRemoteGenericDialogComponent_div_49_Template, 4, 2, "div", 22);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](50, "mat-expansion-panel", 23)(51, "mat-expansion-panel-header")(52, "mat-panel-title")(53, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](54, "settings");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](55);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](56, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](57, "div", 24)(58, "label", 25);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](59);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](60, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](61, "mat-form-field", 4)(62, "input", 26);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("ngModelChange", function GitSetupRemoteGenericDialogComponent_Template_input_ngModelChange_62_listener($event) {
            return ctx.remoteName = $event;
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](63, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](64, "mat-hint");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](65);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](66, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()()()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](67, "mat-expansion-panel", 27)(68, "mat-expansion-panel-header")(69, "mat-panel-title")(70, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](71, "help_outline");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](72);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](73, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](74, "div", 28)(75, "h4");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](76);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](77, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](78, "p");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](79);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](80, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](81, "h4");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](82);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](83, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](84, "p");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](85);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](86, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](87, "h4");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](88);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](89, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](90, "p");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](91);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](92, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](93, "h4");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](94);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](95, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](96, "p");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](97);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](98, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()()()()();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](99, "mat-dialog-actions", 29)(100, "button", 30);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("click", function GitSetupRemoteGenericDialogComponent_Template_button_click_100_listener() {
            return ctx.onCancel();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](101);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](102, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementStart"](103, "button", 31);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵlistener"]("click", function GitSetupRemoteGenericDialogComponent_Template_button_click_103_listener() {
            return ctx.onSetup();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtemplate"](104, GitSetupRemoteGenericDialogComponent_mat_spinner_104_Template, 1, 0, "mat-spinner", 32);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtext"](105);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](106, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipe"](107, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵelementEnd"]()();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](2, 48, "GIT_REMOTE.GENERIC_TITLE"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](8);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](10, 50, "GIT_REMOTE.GENERIC_DESC"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](13, 52, "GIT_REMOTE.REMOTE_URL"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngModel", ctx.remoteUrl)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](16, 54, "GIT_REMOTE.REMOTE_URL_PLACEHOLDER"))("disabled", ctx.isSetting);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", !ctx.isParsing && !ctx.urlInfo);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.isParsing);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.urlInfo == null ? null : ctx.urlInfo.isValid);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.urlInfo && !ctx.urlInfo.isValid);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](23, 56, "GIT_REMOTE.REMOTE_URL_HINT"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", (ctx.urlInfo == null ? null : ctx.urlInfo.isValid) && ctx.getProviderInfo());
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](27, 58, "GIT_REMOTE.ACCOUNT_USERNAME"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngModel", ctx.accountUsername)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](30, 60, "GIT_REMOTE.ACCOUNT_USERNAME_PLACEHOLDER"))("disabled", ctx.isSetting);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](5);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](35, 62, "GIT_REMOTE.ACCOUNT_USERNAME_HINT"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.knownAccounts.length > 0);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngModel", ctx.pushAfterAdd)("disabled", ctx.isSetting);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](40, 64, "GIT_REMOTE.AUTO_PUSH"), " ");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("disabled", !ctx.isFormValid() || ctx.isChecking || ctx.isSetting);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.isChecking);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", !ctx.isChecking);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate1"](" ", ctx.isChecking ? _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](45, 66, "GIT_REMOTE.CHECKING") : _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](46, 68, "GIT_REMOTE.CHECK_REMOTE"), " ");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.checkResult == null ? null : ctx.checkResult.isReachable);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.error);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.gitError);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](6);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](56, 70, "GIT_REMOTE.ADVANCED_OPTIONS"), " ");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](4);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](60, 72, "GIT_REMOTE.REMOTE_NAME"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngModel", ctx.remoteName)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](63, 74, "GIT_REMOTE.REMOTE_NAME_PLACEHOLDER"))("disabled", ctx.isSetting);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](66, 76, "GIT_REMOTE.REMOTE_NAME_HINT"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](7);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](73, 78, "GIT_REMOTE.HELP_TITLE"), " ");
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](4);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](77, 80, "GIT_REMOTE.HELP_STEP1_TITLE"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](80, 82, "GIT_REMOTE.HELP_STEP1_DESC"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](83, 84, "GIT_REMOTE.HELP_STEP2_TITLE"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](86, 86, "GIT_REMOTE.HELP_STEP2_DESC"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](89, 88, "GIT_REMOTE.HELP_STEP3_TITLE"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](92, 90, "GIT_REMOTE.HELP_STEP3_DESC"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](95, 92, "GIT_REMOTE.HELP_STEP4_TITLE"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](98, 94, "GIT_REMOTE.HELP_STEP4_DESC"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("disabled", ctx.isSetting);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](102, 96, "COMMON.CANCEL"));
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("disabled", ctx.isSetting || !ctx.isFormValid());
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵproperty"]("ngIf", ctx.isSetting);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵtextInterpolate1"](" ", ctx.isSetting ? _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](106, 98, "GIT_REMOTE.CONFIGURING") : _angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵpipeBind1"](107, 100, "GIT_REMOTE.CONFIGURE_BTN"), " ");
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_6__.NgForOf, _angular_common__WEBPACK_IMPORTED_MODULE_6__.NgIf, _angular_material_legacy_checkbox__WEBPACK_IMPORTED_MODULE_7__.MatLegacyCheckbox, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_8__.MatLegacyFormField, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_8__.MatLegacyHint, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_8__.MatLegacySuffix, _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_9__.MatLegacyInput, _angular_material_expansion__WEBPACK_IMPORTED_MODULE_10__.MatExpansionPanel, _angular_material_expansion__WEBPACK_IMPORTED_MODULE_10__.MatExpansionPanelHeader, _angular_material_expansion__WEBPACK_IMPORTED_MODULE_10__.MatExpansionPanelTitle, _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_11__.MatLegacyButton, _angular_material_icon__WEBPACK_IMPORTED_MODULE_12__.MatIcon, _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_13__.MatLegacyProgressSpinner, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_3__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_3__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_3__.MatLegacyDialogActions, _angular_forms__WEBPACK_IMPORTED_MODULE_14__.DefaultValueAccessor, _angular_forms__WEBPACK_IMPORTED_MODULE_14__.NgControlStatus, _angular_forms__WEBPACK_IMPORTED_MODULE_14__.NgModel, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_5__.TranslatePipe],
      styles: [".setup-form[_ngcontent-%COMP%] {\n  min-width: 550px;\n  max-width: 600px;\n  padding: 16px 0;\n}\n\n.instructions[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: flex-start;\n  gap: 12px;\n  padding: 16px;\n  background-color: var(--mde-accent-light);\n  border-radius: 4px;\n  margin-bottom: 24px;\n}\n.instructions[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: var(--mde-icon-accent-blue);\n  margin-top: 2px;\n}\n.instructions[_ngcontent-%COMP%]   p[_ngcontent-%COMP%] {\n  margin: 0;\n  color: var(--mde-text-primary);\n  line-height: 1.5;\n}\n\n.full-width[_ngcontent-%COMP%] {\n  width: 100%;\n  margin-bottom: 16px;\n}\n\n.known-accounts[_ngcontent-%COMP%] {\n  display: flex;\n  flex-wrap: wrap;\n  align-items: center;\n  gap: 8px;\n  margin: -4px 0 16px;\n  font-size: 0.9em;\n}\n.known-accounts[_ngcontent-%COMP%]   .known-accounts-label[_ngcontent-%COMP%] {\n  color: var(--mde-text-secondary);\n}\n.known-accounts[_ngcontent-%COMP%]   button[_ngcontent-%COMP%] {\n  line-height: 30px;\n}\n.known-accounts[_ngcontent-%COMP%]   button[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 18px;\n  height: 18px;\n  width: 18px;\n  margin-right: 4px;\n}\n.known-accounts[_ngcontent-%COMP%]   button.selected[_ngcontent-%COMP%] {\n  border-color: var(--mde-icon-accent-blue);\n  color: var(--mde-icon-accent-blue);\n}\n\n.github-pat-warning[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: flex-start;\n  gap: 8px;\n  padding: 12px;\n  background-color: var(--mde-warning-bg);\n  border-radius: 4px;\n  margin-bottom: 16px;\n  border-left: 4px solid var(--mde-warning-fg);\n}\n.github-pat-warning[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: var(--mde-icon-accent-orange);\n  flex-shrink: 0;\n  margin-top: 2px;\n}\n.github-pat-warning[_ngcontent-%COMP%]   span[_ngcontent-%COMP%] {\n  color: var(--mde-warning-fg);\n  font-size: 0.9em;\n  line-height: 1.5;\n}\n.github-pat-warning[_ngcontent-%COMP%]   span[_ngcontent-%COMP%]   a[_ngcontent-%COMP%] {\n  font-weight: 500;\n}\n\n.provider-badge[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n  padding: 8px 12px;\n  background-color: var(--mde-bg-tertiary);\n  border-radius: 4px;\n  margin-bottom: 16px;\n  font-size: 0.9em;\n}\n.provider-badge[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 20px;\n  height: 20px;\n  width: 20px;\n}\n.provider-badge[_ngcontent-%COMP%]   .auto-create-badge[_ngcontent-%COMP%] {\n  margin-left: auto;\n  padding: 2px 8px;\n  background-color: var(--mde-success-bg);\n  color: var(--mde-success-fg);\n  border-radius: 12px;\n  font-size: 0.85em;\n}\n\n.section-divider[_ngcontent-%COMP%] {\n  margin: 20px 0;\n}\n\n.section-title[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n  font-size: 1em;\n  font-weight: 500;\n  color: var(--mde-text-primary);\n  margin: 16px 0;\n}\n.section-title[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 20px;\n  height: 20px;\n  width: 20px;\n  color: var(--mde-icon-color);\n}\n\n.saved-token-section[_ngcontent-%COMP%] {\n  margin-bottom: 16px;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%] {\n  padding: 16px;\n  background-color: var(--mde-bg-secondary);\n  border-radius: 8px;\n  border: 2px solid transparent;\n  transition: border-color 0.2s, background-color 0.2s;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card.selected[_ngcontent-%COMP%] {\n  border-color: var(--mde-accent-primary);\n  background-color: var(--mde-bg-selected);\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-header[_ngcontent-%COMP%] {\n  margin-bottom: 8px;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-header[_ngcontent-%COMP%]   mat-checkbox[_ngcontent-%COMP%] {\n  font-weight: 500;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 12px;\n  padding: 12px;\n  background-color: var(--mde-bg-primary);\n  border-radius: 4px;\n  margin-top: 8px;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%]    > mat-icon[_ngcontent-%COMP%] {\n  font-size: 24px;\n  height: 24px;\n  width: 24px;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%]    > mat-icon.valid[_ngcontent-%COMP%] {\n  color: var(--mde-success-fg);\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%]    > mat-icon.invalid[_ngcontent-%COMP%] {\n  color: var(--mde-error-fg);\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%]   .token-details[_ngcontent-%COMP%] {\n  display: flex;\n  flex-direction: column;\n  gap: 4px;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%]   .token-details[_ngcontent-%COMP%]   .username[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 4px;\n  font-size: 1em;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%]   .token-details[_ngcontent-%COMP%]   .username[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 18px;\n  height: 18px;\n  width: 18px;\n  color: var(--mde-icon-color);\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%]   .token-details[_ngcontent-%COMP%]   .status[_ngcontent-%COMP%] {\n  font-size: 0.85em;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%]   .token-details[_ngcontent-%COMP%]   .status.valid[_ngcontent-%COMP%] {\n  color: var(--mde-success-fg);\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-info[_ngcontent-%COMP%]   .token-details[_ngcontent-%COMP%]   .status.invalid[_ngcontent-%COMP%] {\n  color: var(--mde-error-fg);\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-warning[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: flex-start;\n  gap: 8px;\n  padding: 8px 12px;\n  background-color: var(--mde-warning-bg);\n  border-radius: 4px;\n  margin-top: 12px;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-warning[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 18px;\n  height: 18px;\n  width: 18px;\n  flex-shrink: 0;\n}\n.saved-token-section[_ngcontent-%COMP%]   .saved-token-card[_ngcontent-%COMP%]   .saved-token-warning[_ngcontent-%COMP%]   span[_ngcontent-%COMP%] {\n  font-size: 0.85em;\n  color: var(--mde-warning-fg);\n  line-height: 1.4;\n}\n.saved-token-section[_ngcontent-%COMP%]   .or-divider[_ngcontent-%COMP%] {\n  text-align: center;\n  margin: 16px 0;\n  color: var(--mde-text-secondary);\n  font-size: 0.9em;\n}\n.saved-token-section[_ngcontent-%COMP%]   .or-divider[_ngcontent-%COMP%]   span[_ngcontent-%COMP%] {\n  background-color: var(--mde-bg-primary);\n  padding: 0 12px;\n}\n\n.saved-accounts-section[_ngcontent-%COMP%] {\n  margin-bottom: 16px;\n}\n.saved-accounts-section[_ngcontent-%COMP%]   .account-repo-hint[_ngcontent-%COMP%] {\n  font-size: 0.8em;\n  color: var(--mde-text-secondary);\n  margin-left: 4px;\n}\n.saved-accounts-section[_ngcontent-%COMP%]   mat-option[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  margin-right: 8px;\n  font-size: 20px;\n  height: 20px;\n  width: 20px;\n  vertical-align: middle;\n}\n\n.validate-button[_ngcontent-%COMP%] {\n  margin-bottom: 16px;\n}\n.validate-button[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  margin-right: 8px;\n}\n\n.validation-result[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n  padding: 12px;\n  border-radius: 4px;\n  margin-bottom: 16px;\n}\n.validation-result.success[_ngcontent-%COMP%] {\n  background-color: var(--mde-success-bg);\n  color: var(--mde-success-fg);\n}\n.validation-result.success[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: var(--mde-success-fg);\n}\n.validation-result.warning[_ngcontent-%COMP%] {\n  background-color: var(--mde-warning-bg);\n  color: var(--mde-warning-fg);\n}\n.validation-result.warning[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: var(--mde-icon-accent-orange);\n}\n.validation-result.error[_ngcontent-%COMP%] {\n  background-color: var(--mde-error-bg);\n  color: var(--mde-error-fg);\n}\n.validation-result.error[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: var(--mde-error-fg);\n}\n\n.options[_ngcontent-%COMP%] {\n  margin: 20px 0;\n}\n.options[_ngcontent-%COMP%]   mat-checkbox[_ngcontent-%COMP%] {\n  display: block;\n  margin-bottom: 12px;\n}\n\n.advanced-panel[_ngcontent-%COMP%] {\n  margin: 16px 0;\n  box-shadow: none !important;\n  border: 1px solid var(--mde-border-color);\n}\n.advanced-panel[_ngcontent-%COMP%]   mat-panel-title[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n  font-size: 0.95em;\n}\n.advanced-panel[_ngcontent-%COMP%]   mat-panel-title[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 20px;\n  height: 20px;\n  width: 20px;\n}\n\n.advanced-content[_ngcontent-%COMP%] {\n  padding-top: 16px;\n}\n\n.auth-method-section[_ngcontent-%COMP%] {\n  margin-bottom: 20px;\n}\n.auth-method-section[_ngcontent-%COMP%]   .field-label[_ngcontent-%COMP%] {\n  display: block;\n  margin-bottom: 12px;\n  font-size: 0.9em;\n  color: var(--mde-text-secondary);\n}\n.auth-method-section[_ngcontent-%COMP%]   mat-radio-group[_ngcontent-%COMP%] {\n  display: flex;\n  flex-direction: column;\n  gap: 8px;\n}\n.auth-method-section[_ngcontent-%COMP%]   mat-radio-button[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  margin-right: 4px;\n  font-size: 18px;\n  height: 18px;\n  width: 18px;\n  vertical-align: middle;\n}\n\n.auto-create-section[_ngcontent-%COMP%] {\n  margin-top: 16px;\n}\n.auto-create-section[_ngcontent-%COMP%]   mat-divider[_ngcontent-%COMP%] {\n  margin-bottom: 16px;\n}\n.auto-create-section[_ngcontent-%COMP%]   h4[_ngcontent-%COMP%] {\n  font-size: 0.95em;\n  font-weight: 500;\n  color: var(--mde-text-primary);\n  margin: 0 0 12px 0;\n}\n\n.create-repo-options[_ngcontent-%COMP%] {\n  margin-top: 12px;\n  padding-left: 28px;\n}\n\n.visibility-option[_ngcontent-%COMP%] {\n  margin: 12px 0 16px 0;\n}\n.visibility-option[_ngcontent-%COMP%]   mat-radio-group[_ngcontent-%COMP%] {\n  display: flex;\n  gap: 24px;\n}\n.visibility-option[_ngcontent-%COMP%]   mat-radio-button[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  margin-right: 4px;\n  font-size: 18px;\n  height: 18px;\n  width: 18px;\n  vertical-align: middle;\n}\n\n.error-message[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n  padding: 12px;\n  background-color: var(--mde-error-bg);\n  border-radius: 4px;\n  margin-top: 16px;\n  color: var(--mde-error-fg);\n}\n.error-message[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: var(--mde-error-fg);\n}\n\n.help-panel[_ngcontent-%COMP%] {\n  margin-top: 16px;\n  box-shadow: none !important;\n  border: 1px solid var(--mde-border-color);\n}\n.help-panel[_ngcontent-%COMP%]   mat-panel-title[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n  font-size: 0.95em;\n}\n.help-panel[_ngcontent-%COMP%]   mat-panel-title[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 20px;\n  height: 20px;\n  width: 20px;\n}\n\n.help-content[_ngcontent-%COMP%] {\n  padding-top: 8px;\n}\n.help-content[_ngcontent-%COMP%]   h4[_ngcontent-%COMP%] {\n  font-size: 0.95em;\n  font-weight: 500;\n  color: var(--mde-text-primary);\n  margin: 16px 0 8px 0;\n}\n.help-content[_ngcontent-%COMP%]   h4[_ngcontent-%COMP%]:first-child {\n  margin-top: 0;\n}\n.help-content[_ngcontent-%COMP%]   p[_ngcontent-%COMP%] {\n  margin: 0;\n  color: var(--mde-text-secondary);\n  font-size: 0.9em;\n  line-height: 1.5;\n}\n\nmat-dialog-content[_ngcontent-%COMP%] {\n  padding: 0 24px !important;\n  max-height: 70vh;\n}\n\nmat-dialog-actions[_ngcontent-%COMP%] {\n  padding: 16px 24px !important;\n}\nmat-dialog-actions[_ngcontent-%COMP%]   mat-spinner[_ngcontent-%COMP%] {\n  vertical-align: middle;\n}\n\n.suffix-icon-valid[_ngcontent-%COMP%] {\n  color: var(--mde-success-fg);\n}\n\n.suffix-icon-invalid[_ngcontent-%COMP%] {\n  color: var(--mde-error-fg);\n}\n\n.link-accent[_ngcontent-%COMP%] {\n  color: var(--mde-accent-primary);\n}\n\n.field-label[_ngcontent-%COMP%] {\n  display: block;\n  margin: 8px 0 4px;\n  font-size: 12px;\n  font-weight: 500;\n  opacity: 0.85;\n}\n\n.git-error[_ngcontent-%COMP%] {\n  margin: 8px 0;\n  padding: 10px 12px;\n  border-left: 3px solid #d32f2f;\n  background: rgba(211, 47, 47, 0.06);\n  border-radius: 4px;\n}\n.git-error[_ngcontent-%COMP%]   pre[_ngcontent-%COMP%] {\n  margin: 0;\n  white-space: pre-wrap;\n  word-break: break-word;\n  font-size: 12px;\n  font-family: \"JetBrains Mono\", \"Fira Code\", monospace;\n}\n.git-error[_ngcontent-%COMP%]   .login-hint[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: flex-start;\n  gap: 8px;\n  margin: 10px 0 0;\n  font-size: 13px;\n}\n.git-error[_ngcontent-%COMP%]   .login-hint[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 18px;\n  width: 18px;\n  height: 18px;\n  margin-top: 1px;\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvZ2l0L2RpYWxvZ3MvZ2l0LXNldHVwLXJlbW90ZS1nZW5lcmljLWRpYWxvZy9naXQtc2V0dXAtcmVtb3RlLWdlbmVyaWMtZGlhbG9nLmNvbXBvbmVudC5zY3NzIl0sIm5hbWVzIjpbXSwibWFwcGluZ3MiOiJBQUFBO0VBQ0UsZ0JBQUE7RUFDQSxnQkFBQTtFQUNBLGVBQUE7QUFDRjs7QUFFQTtFQUNFLGFBQUE7RUFDQSx1QkFBQTtFQUNBLFNBQUE7RUFDQSxhQUFBO0VBQ0EseUNBQUE7RUFDQSxrQkFBQTtFQUNBLG1CQUFBO0FBQ0Y7QUFDRTtFQUNFLGtDQUFBO0VBQ0EsZUFBQTtBQUNKO0FBRUU7RUFDRSxTQUFBO0VBQ0EsOEJBQUE7RUFDQSxnQkFBQTtBQUFKOztBQUlBO0VBQ0UsV0FBQTtFQUNBLG1CQUFBO0FBREY7O0FBSUE7RUFDRSxhQUFBO0VBQ0EsZUFBQTtFQUNBLG1CQUFBO0VBQ0EsUUFBQTtFQUNBLG1CQUFBO0VBQ0EsZ0JBQUE7QUFERjtBQUdFO0VBQ0UsZ0NBQUE7QUFESjtBQUlFO0VBQ0UsaUJBQUE7QUFGSjtBQUlJO0VBQ0UsZUFBQTtFQUNBLFlBQUE7RUFDQSxXQUFBO0VBQ0EsaUJBQUE7QUFGTjtBQUtJO0VBQ0UseUNBQUE7RUFDQSxrQ0FBQTtBQUhOOztBQVFBO0VBQ0UsYUFBQTtFQUNBLHVCQUFBO0VBQ0EsUUFBQTtFQUNBLGFBQUE7RUFDQSx1Q0FBQTtFQUNBLGtCQUFBO0VBQ0EsbUJBQUE7RUFDQSw0Q0FBQTtBQUxGO0FBT0U7RUFDRSxvQ0FBQTtFQUNBLGNBQUE7RUFDQSxlQUFBO0FBTEo7QUFRRTtFQUNFLDRCQUFBO0VBQ0EsZ0JBQUE7RUFDQSxnQkFBQTtBQU5KO0FBUUk7RUFDRSxnQkFBQTtBQU5OOztBQVdBO0VBQ0UsYUFBQTtFQUNBLG1CQUFBO0VBQ0EsUUFBQTtFQUNBLGlCQUFBO0VBQ0Esd0NBQUE7RUFDQSxrQkFBQTtFQUNBLG1CQUFBO0VBQ0EsZ0JBQUE7QUFSRjtBQVVFO0VBQ0UsZUFBQTtFQUNBLFlBQUE7RUFDQSxXQUFBO0FBUko7QUFXRTtFQUNFLGlCQUFBO0VBQ0EsZ0JBQUE7RUFDQSx1Q0FBQTtFQUNBLDRCQUFBO0VBQ0EsbUJBQUE7RUFDQSxpQkFBQTtBQVRKOztBQWFBO0VBQ0UsY0FBQTtBQVZGOztBQWFBO0VBQ0UsYUFBQTtFQUNBLG1CQUFBO0VBQ0EsUUFBQTtFQUNBLGNBQUE7RUFDQSxnQkFBQTtFQUNBLDhCQUFBO0VBQ0EsY0FBQTtBQVZGO0FBWUU7RUFDRSxlQUFBO0VBQ0EsWUFBQTtFQUNBLFdBQUE7RUFDQSw0QkFBQTtBQVZKOztBQWNBO0VBQ0UsbUJBQUE7QUFYRjtBQWFFO0VBQ0UsYUFBQTtFQUNBLHlDQUFBO0VBQ0Esa0JBQUE7RUFDQSw2QkFBQTtFQUNBLG9EQUFBO0FBWEo7QUFhSTtFQUNFLHVDQUFBO0VBQ0Esd0NBQUE7QUFYTjtBQWNJO0VBQ0Usa0JBQUE7QUFaTjtBQWNNO0VBQ0UsZ0JBQUE7QUFaUjtBQWdCSTtFQUNFLGFBQUE7RUFDQSxtQkFBQTtFQUNBLFNBQUE7RUFDQSxhQUFBO0VBQ0EsdUNBQUE7RUFDQSxrQkFBQTtFQUNBLGVBQUE7QUFkTjtBQWdCTTtFQUNFLGVBQUE7RUFDQSxZQUFBO0VBQ0EsV0FBQTtBQWRSO0FBZ0JRO0VBQ0UsNEJBQUE7QUFkVjtBQWlCUTtFQUNFLDBCQUFBO0FBZlY7QUFtQk07RUFDRSxhQUFBO0VBQ0Esc0JBQUE7RUFDQSxRQUFBO0FBakJSO0FBbUJRO0VBQ0UsYUFBQTtFQUNBLG1CQUFBO0VBQ0EsUUFBQTtFQUNBLGNBQUE7QUFqQlY7QUFtQlU7RUFDRSxlQUFBO0VBQ0EsWUFBQTtFQUNBLFdBQUE7RUFDQSw0QkFBQTtBQWpCWjtBQXFCUTtFQUNFLGlCQUFBO0FBbkJWO0FBcUJVO0VBQ0UsNEJBQUE7QUFuQlo7QUFzQlU7RUFDRSwwQkFBQTtBQXBCWjtBQTBCSTtFQUNFLGFBQUE7RUFDQSx1QkFBQTtFQUNBLFFBQUE7RUFDQSxpQkFBQTtFQUNBLHVDQUFBO0VBQ0Esa0JBQUE7RUFDQSxnQkFBQTtBQXhCTjtBQTBCTTtFQUNFLGVBQUE7RUFDQSxZQUFBO0VBQ0EsV0FBQTtFQUNBLGNBQUE7QUF4QlI7QUEyQk07RUFDRSxpQkFBQTtFQUNBLDRCQUFBO0VBQ0EsZ0JBQUE7QUF6QlI7QUE4QkU7RUFDRSxrQkFBQTtFQUNBLGNBQUE7RUFDQSxnQ0FBQTtFQUNBLGdCQUFBO0FBNUJKO0FBOEJJO0VBQ0UsdUNBQUE7RUFDQSxlQUFBO0FBNUJOOztBQWlDQTtFQUNFLG1CQUFBO0FBOUJGO0FBZ0NFO0VBQ0UsZ0JBQUE7RUFDQSxnQ0FBQTtFQUNBLGdCQUFBO0FBOUJKO0FBaUNFO0VBQ0UsaUJBQUE7RUFDQSxlQUFBO0VBQ0EsWUFBQTtFQUNBLFdBQUE7RUFDQSxzQkFBQTtBQS9CSjs7QUFtQ0E7RUFDRSxtQkFBQTtBQWhDRjtBQWtDRTtFQUNFLGlCQUFBO0FBaENKOztBQW9DQTtFQUNFLGFBQUE7RUFDQSxtQkFBQTtFQUNBLFFBQUE7RUFDQSxhQUFBO0VBQ0Esa0JBQUE7RUFDQSxtQkFBQTtBQWpDRjtBQW1DRTtFQUNFLHVDQUFBO0VBQ0EsNEJBQUE7QUFqQ0o7QUFtQ0k7RUFDRSw0QkFBQTtBQWpDTjtBQXFDRTtFQUNFLHVDQUFBO0VBQ0EsNEJBQUE7QUFuQ0o7QUFxQ0k7RUFDRSxvQ0FBQTtBQW5DTjtBQXVDRTtFQUNFLHFDQUFBO0VBQ0EsMEJBQUE7QUFyQ0o7QUF1Q0k7RUFDRSwwQkFBQTtBQXJDTjs7QUEwQ0E7RUFDRSxjQUFBO0FBdkNGO0FBeUNFO0VBQ0UsY0FBQTtFQUNBLG1CQUFBO0FBdkNKOztBQTJDQTtFQUNFLGNBQUE7RUFDQSwyQkFBQTtFQUNBLHlDQUFBO0FBeENGO0FBMENFO0VBQ0UsYUFBQTtFQUNBLG1CQUFBO0VBQ0EsUUFBQTtFQUNBLGlCQUFBO0FBeENKO0FBMENJO0VBQ0UsZUFBQTtFQUNBLFlBQUE7RUFDQSxXQUFBO0FBeENOOztBQTZDQTtFQUNFLGlCQUFBO0FBMUNGOztBQTZDQTtFQUNFLG1CQUFBO0FBMUNGO0FBNENFO0VBQ0UsY0FBQTtFQUNBLG1CQUFBO0VBQ0EsZ0JBQUE7RUFDQSxnQ0FBQTtBQTFDSjtBQTZDRTtFQUNFLGFBQUE7RUFDQSxzQkFBQTtFQUNBLFFBQUE7QUEzQ0o7QUErQ0k7RUFDRSxpQkFBQTtFQUNBLGVBQUE7RUFDQSxZQUFBO0VBQ0EsV0FBQTtFQUNBLHNCQUFBO0FBN0NOOztBQWtEQTtFQUNFLGdCQUFBO0FBL0NGO0FBaURFO0VBQ0UsbUJBQUE7QUEvQ0o7QUFrREU7RUFDRSxpQkFBQTtFQUNBLGdCQUFBO0VBQ0EsOEJBQUE7RUFDQSxrQkFBQTtBQWhESjs7QUFvREE7RUFDRSxnQkFBQTtFQUNBLGtCQUFBO0FBakRGOztBQW9EQTtFQUNFLHFCQUFBO0FBakRGO0FBbURFO0VBQ0UsYUFBQTtFQUNBLFNBQUE7QUFqREo7QUFxREk7RUFDRSxpQkFBQTtFQUNBLGVBQUE7RUFDQSxZQUFBO0VBQ0EsV0FBQTtFQUNBLHNCQUFBO0FBbkROOztBQXdEQTtFQUNFLGFBQUE7RUFDQSxtQkFBQTtFQUNBLFFBQUE7RUFDQSxhQUFBO0VBQ0EscUNBQUE7RUFDQSxrQkFBQTtFQUNBLGdCQUFBO0VBQ0EsMEJBQUE7QUFyREY7QUF1REU7RUFDRSwwQkFBQTtBQXJESjs7QUF5REE7RUFDRSxnQkFBQTtFQUNBLDJCQUFBO0VBQ0EseUNBQUE7QUF0REY7QUF3REU7RUFDRSxhQUFBO0VBQ0EsbUJBQUE7RUFDQSxRQUFBO0VBQ0EsaUJBQUE7QUF0REo7QUF3REk7RUFDRSxlQUFBO0VBQ0EsWUFBQTtFQUNBLFdBQUE7QUF0RE47O0FBMkRBO0VBQ0UsZ0JBQUE7QUF4REY7QUEwREU7RUFDRSxpQkFBQTtFQUNBLGdCQUFBO0VBQ0EsOEJBQUE7RUFDQSxvQkFBQTtBQXhESjtBQTBESTtFQUNFLGFBQUE7QUF4RE47QUE0REU7RUFDRSxTQUFBO0VBQ0EsZ0NBQUE7RUFDQSxnQkFBQTtFQUNBLGdCQUFBO0FBMURKOztBQThEQTtFQUNFLDBCQUFBO0VBQ0EsZ0JBQUE7QUEzREY7O0FBOERBO0VBQ0UsNkJBQUE7QUEzREY7QUE2REU7RUFDRSxzQkFBQTtBQTNESjs7QUFnRUE7RUFDRSw0QkFBQTtBQTdERjs7QUFnRUE7RUFDRSwwQkFBQTtBQTdERjs7QUFnRUE7RUFDRSxnQ0FBQTtBQTdERjs7QUFpRUE7RUFDRSxjQUFBO0VBQ0EsaUJBQUE7RUFDQSxlQUFBO0VBQ0EsZ0JBQUE7RUFDQSxhQUFBO0FBOURGOztBQWlFQTtFQUNFLGFBQUE7RUFDQSxrQkFBQTtFQUNBLDhCQUFBO0VBQ0EsbUNBQUE7RUFDQSxrQkFBQTtBQTlERjtBQWdFRTtFQUNFLFNBQUE7RUFDQSxxQkFBQTtFQUNBLHNCQUFBO0VBQ0EsZUFBQTtFQUNBLHFEQUFBO0FBOURKO0FBaUVFO0VBQ0UsYUFBQTtFQUNBLHVCQUFBO0VBQ0EsUUFBQTtFQUNBLGdCQUFBO0VBQ0EsZUFBQTtBQS9ESjtBQWlFSTtFQUFXLGVBQUE7RUFBaUIsV0FBQTtFQUFhLFlBQUE7RUFBYyxlQUFBO0FBM0QzRCIsInNvdXJjZXNDb250ZW50IjpbIi5zZXR1cC1mb3JtIHtcbiAgbWluLXdpZHRoOiA1NTBweDtcbiAgbWF4LXdpZHRoOiA2MDBweDtcbiAgcGFkZGluZzogMTZweCAwO1xufVxuXG4uaW5zdHJ1Y3Rpb25zIHtcbiAgZGlzcGxheTogZmxleDtcbiAgYWxpZ24taXRlbXM6IGZsZXgtc3RhcnQ7XG4gIGdhcDogMTJweDtcbiAgcGFkZGluZzogMTZweDtcbiAgYmFja2dyb3VuZC1jb2xvcjogdmFyKC0tbWRlLWFjY2VudC1saWdodCk7XG4gIGJvcmRlci1yYWRpdXM6IDRweDtcbiAgbWFyZ2luLWJvdHRvbTogMjRweDtcblxuICBtYXQtaWNvbiB7XG4gICAgY29sb3I6IHZhcigtLW1kZS1pY29uLWFjY2VudC1ibHVlKTtcbiAgICBtYXJnaW4tdG9wOiAycHg7XG4gIH1cblxuICBwIHtcbiAgICBtYXJnaW46IDA7XG4gICAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXByaW1hcnkpO1xuICAgIGxpbmUtaGVpZ2h0OiAxLjU7XG4gIH1cbn1cblxuLmZ1bGwtd2lkdGgge1xuICB3aWR0aDogMTAwJTtcbiAgbWFyZ2luLWJvdHRvbTogMTZweDtcbn1cblxuLmtub3duLWFjY291bnRzIHtcbiAgZGlzcGxheTogZmxleDtcbiAgZmxleC13cmFwOiB3cmFwO1xuICBhbGlnbi1pdGVtczogY2VudGVyO1xuICBnYXA6IDhweDtcbiAgbWFyZ2luOiAtNHB4IDAgMTZweDtcbiAgZm9udC1zaXplOiAwLjllbTtcblxuICAua25vd24tYWNjb3VudHMtbGFiZWwge1xuICAgIGNvbG9yOiB2YXIoLS1tZGUtdGV4dC1zZWNvbmRhcnkpO1xuICB9XG5cbiAgYnV0dG9uIHtcbiAgICBsaW5lLWhlaWdodDogMzBweDtcblxuICAgIG1hdC1pY29uIHtcbiAgICAgIGZvbnQtc2l6ZTogMThweDtcbiAgICAgIGhlaWdodDogMThweDtcbiAgICAgIHdpZHRoOiAxOHB4O1xuICAgICAgbWFyZ2luLXJpZ2h0OiA0cHg7XG4gICAgfVxuXG4gICAgJi5zZWxlY3RlZCB7XG4gICAgICBib3JkZXItY29sb3I6IHZhcigtLW1kZS1pY29uLWFjY2VudC1ibHVlKTtcbiAgICAgIGNvbG9yOiB2YXIoLS1tZGUtaWNvbi1hY2NlbnQtYmx1ZSk7XG4gICAgfVxuICB9XG59XG5cbi5naXRodWItcGF0LXdhcm5pbmcge1xuICBkaXNwbGF5OiBmbGV4O1xuICBhbGlnbi1pdGVtczogZmxleC1zdGFydDtcbiAgZ2FwOiA4cHg7XG4gIHBhZGRpbmc6IDEycHg7XG4gIGJhY2tncm91bmQtY29sb3I6IHZhcigtLW1kZS13YXJuaW5nLWJnKTtcbiAgYm9yZGVyLXJhZGl1czogNHB4O1xuICBtYXJnaW4tYm90dG9tOiAxNnB4O1xuICBib3JkZXItbGVmdDogNHB4IHNvbGlkIHZhcigtLW1kZS13YXJuaW5nLWZnKTtcblxuICBtYXQtaWNvbiB7XG4gICAgY29sb3I6IHZhcigtLW1kZS1pY29uLWFjY2VudC1vcmFuZ2UpO1xuICAgIGZsZXgtc2hyaW5rOiAwO1xuICAgIG1hcmdpbi10b3A6IDJweDtcbiAgfVxuXG4gIHNwYW4ge1xuICAgIGNvbG9yOiB2YXIoLS1tZGUtd2FybmluZy1mZyk7XG4gICAgZm9udC1zaXplOiAwLjllbTtcbiAgICBsaW5lLWhlaWdodDogMS41O1xuXG4gICAgYSB7XG4gICAgICBmb250LXdlaWdodDogNTAwO1xuICAgIH1cbiAgfVxufVxuXG4ucHJvdmlkZXItYmFkZ2Uge1xuICBkaXNwbGF5OiBmbGV4O1xuICBhbGlnbi1pdGVtczogY2VudGVyO1xuICBnYXA6IDhweDtcbiAgcGFkZGluZzogOHB4IDEycHg7XG4gIGJhY2tncm91bmQtY29sb3I6IHZhcigtLW1kZS1iZy10ZXJ0aWFyeSk7XG4gIGJvcmRlci1yYWRpdXM6IDRweDtcbiAgbWFyZ2luLWJvdHRvbTogMTZweDtcbiAgZm9udC1zaXplOiAwLjllbTtcblxuICBtYXQtaWNvbiB7XG4gICAgZm9udC1zaXplOiAyMHB4O1xuICAgIGhlaWdodDogMjBweDtcbiAgICB3aWR0aDogMjBweDtcbiAgfVxuXG4gIC5hdXRvLWNyZWF0ZS1iYWRnZSB7XG4gICAgbWFyZ2luLWxlZnQ6IGF1dG87XG4gICAgcGFkZGluZzogMnB4IDhweDtcbiAgICBiYWNrZ3JvdW5kLWNvbG9yOiB2YXIoLS1tZGUtc3VjY2Vzcy1iZyk7XG4gICAgY29sb3I6IHZhcigtLW1kZS1zdWNjZXNzLWZnKTtcbiAgICBib3JkZXItcmFkaXVzOiAxMnB4O1xuICAgIGZvbnQtc2l6ZTogMC44NWVtO1xuICB9XG59XG5cbi5zZWN0aW9uLWRpdmlkZXIge1xuICBtYXJnaW46IDIwcHggMDtcbn1cblxuLnNlY3Rpb24tdGl0bGUge1xuICBkaXNwbGF5OiBmbGV4O1xuICBhbGlnbi1pdGVtczogY2VudGVyO1xuICBnYXA6IDhweDtcbiAgZm9udC1zaXplOiAxZW07XG4gIGZvbnQtd2VpZ2h0OiA1MDA7XG4gIGNvbG9yOiB2YXIoLS1tZGUtdGV4dC1wcmltYXJ5KTtcbiAgbWFyZ2luOiAxNnB4IDA7XG5cbiAgbWF0LWljb24ge1xuICAgIGZvbnQtc2l6ZTogMjBweDtcbiAgICBoZWlnaHQ6IDIwcHg7XG4gICAgd2lkdGg6IDIwcHg7XG4gICAgY29sb3I6IHZhcigtLW1kZS1pY29uLWNvbG9yKTtcbiAgfVxufVxuXG4uc2F2ZWQtdG9rZW4tc2VjdGlvbiB7XG4gIG1hcmdpbi1ib3R0b206IDE2cHg7XG5cbiAgLnNhdmVkLXRva2VuLWNhcmQge1xuICAgIHBhZGRpbmc6IDE2cHg7XG4gICAgYmFja2dyb3VuZC1jb2xvcjogdmFyKC0tbWRlLWJnLXNlY29uZGFyeSk7XG4gICAgYm9yZGVyLXJhZGl1czogOHB4O1xuICAgIGJvcmRlcjogMnB4IHNvbGlkIHRyYW5zcGFyZW50O1xuICAgIHRyYW5zaXRpb246IGJvcmRlci1jb2xvciAwLjJzLCBiYWNrZ3JvdW5kLWNvbG9yIDAuMnM7XG5cbiAgICAmLnNlbGVjdGVkIHtcbiAgICAgIGJvcmRlci1jb2xvcjogdmFyKC0tbWRlLWFjY2VudC1wcmltYXJ5KTtcbiAgICAgIGJhY2tncm91bmQtY29sb3I6IHZhcigtLW1kZS1iZy1zZWxlY3RlZCk7XG4gICAgfVxuXG4gICAgLnNhdmVkLXRva2VuLWhlYWRlciB7XG4gICAgICBtYXJnaW4tYm90dG9tOiA4cHg7XG5cbiAgICAgIG1hdC1jaGVja2JveCB7XG4gICAgICAgIGZvbnQtd2VpZ2h0OiA1MDA7XG4gICAgICB9XG4gICAgfVxuXG4gICAgLnNhdmVkLXRva2VuLWluZm8ge1xuICAgICAgZGlzcGxheTogZmxleDtcbiAgICAgIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gICAgICBnYXA6IDEycHg7XG4gICAgICBwYWRkaW5nOiAxMnB4O1xuICAgICAgYmFja2dyb3VuZC1jb2xvcjogdmFyKC0tbWRlLWJnLXByaW1hcnkpO1xuICAgICAgYm9yZGVyLXJhZGl1czogNHB4O1xuICAgICAgbWFyZ2luLXRvcDogOHB4O1xuXG4gICAgICA+IG1hdC1pY29uIHtcbiAgICAgICAgZm9udC1zaXplOiAyNHB4O1xuICAgICAgICBoZWlnaHQ6IDI0cHg7XG4gICAgICAgIHdpZHRoOiAyNHB4O1xuXG4gICAgICAgICYudmFsaWQge1xuICAgICAgICAgIGNvbG9yOiB2YXIoLS1tZGUtc3VjY2Vzcy1mZyk7XG4gICAgICAgIH1cblxuICAgICAgICAmLmludmFsaWQge1xuICAgICAgICAgIGNvbG9yOiB2YXIoLS1tZGUtZXJyb3ItZmcpO1xuICAgICAgICB9XG4gICAgICB9XG5cbiAgICAgIC50b2tlbi1kZXRhaWxzIHtcbiAgICAgICAgZGlzcGxheTogZmxleDtcbiAgICAgICAgZmxleC1kaXJlY3Rpb246IGNvbHVtbjtcbiAgICAgICAgZ2FwOiA0cHg7XG5cbiAgICAgICAgLnVzZXJuYW1lIHtcbiAgICAgICAgICBkaXNwbGF5OiBmbGV4O1xuICAgICAgICAgIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gICAgICAgICAgZ2FwOiA0cHg7XG4gICAgICAgICAgZm9udC1zaXplOiAxZW07XG5cbiAgICAgICAgICBtYXQtaWNvbiB7XG4gICAgICAgICAgICBmb250LXNpemU6IDE4cHg7XG4gICAgICAgICAgICBoZWlnaHQ6IDE4cHg7XG4gICAgICAgICAgICB3aWR0aDogMThweDtcbiAgICAgICAgICAgIGNvbG9yOiB2YXIoLS1tZGUtaWNvbi1jb2xvcik7XG4gICAgICAgICAgfVxuICAgICAgICB9XG5cbiAgICAgICAgLnN0YXR1cyB7XG4gICAgICAgICAgZm9udC1zaXplOiAwLjg1ZW07XG5cbiAgICAgICAgICAmLnZhbGlkIHtcbiAgICAgICAgICAgIGNvbG9yOiB2YXIoLS1tZGUtc3VjY2Vzcy1mZyk7XG4gICAgICAgICAgfVxuXG4gICAgICAgICAgJi5pbnZhbGlkIHtcbiAgICAgICAgICAgIGNvbG9yOiB2YXIoLS1tZGUtZXJyb3ItZmcpO1xuICAgICAgICAgIH1cbiAgICAgICAgfVxuICAgICAgfVxuICAgIH1cblxuICAgIC5zYXZlZC10b2tlbi13YXJuaW5nIHtcbiAgICAgIGRpc3BsYXk6IGZsZXg7XG4gICAgICBhbGlnbi1pdGVtczogZmxleC1zdGFydDtcbiAgICAgIGdhcDogOHB4O1xuICAgICAgcGFkZGluZzogOHB4IDEycHg7XG4gICAgICBiYWNrZ3JvdW5kLWNvbG9yOiB2YXIoLS1tZGUtd2FybmluZy1iZyk7XG4gICAgICBib3JkZXItcmFkaXVzOiA0cHg7XG4gICAgICBtYXJnaW4tdG9wOiAxMnB4O1xuXG4gICAgICBtYXQtaWNvbiB7XG4gICAgICAgIGZvbnQtc2l6ZTogMThweDtcbiAgICAgICAgaGVpZ2h0OiAxOHB4O1xuICAgICAgICB3aWR0aDogMThweDtcbiAgICAgICAgZmxleC1zaHJpbms6IDA7XG4gICAgICB9XG5cbiAgICAgIHNwYW4ge1xuICAgICAgICBmb250LXNpemU6IDAuODVlbTtcbiAgICAgICAgY29sb3I6IHZhcigtLW1kZS13YXJuaW5nLWZnKTtcbiAgICAgICAgbGluZS1oZWlnaHQ6IDEuNDtcbiAgICAgIH1cbiAgICB9XG4gIH1cblxuICAub3ItZGl2aWRlciB7XG4gICAgdGV4dC1hbGlnbjogY2VudGVyO1xuICAgIG1hcmdpbjogMTZweCAwO1xuICAgIGNvbG9yOiB2YXIoLS1tZGUtdGV4dC1zZWNvbmRhcnkpO1xuICAgIGZvbnQtc2l6ZTogMC45ZW07XG5cbiAgICBzcGFuIHtcbiAgICAgIGJhY2tncm91bmQtY29sb3I6IHZhcigtLW1kZS1iZy1wcmltYXJ5KTtcbiAgICAgIHBhZGRpbmc6IDAgMTJweDtcbiAgICB9XG4gIH1cbn1cblxuLnNhdmVkLWFjY291bnRzLXNlY3Rpb24ge1xuICBtYXJnaW4tYm90dG9tOiAxNnB4O1xuXG4gIC5hY2NvdW50LXJlcG8taGludCB7XG4gICAgZm9udC1zaXplOiAwLjhlbTtcbiAgICBjb2xvcjogdmFyKC0tbWRlLXRleHQtc2Vjb25kYXJ5KTtcbiAgICBtYXJnaW4tbGVmdDogNHB4O1xuICB9XG5cbiAgbWF0LW9wdGlvbiBtYXQtaWNvbiB7XG4gICAgbWFyZ2luLXJpZ2h0OiA4cHg7XG4gICAgZm9udC1zaXplOiAyMHB4O1xuICAgIGhlaWdodDogMjBweDtcbiAgICB3aWR0aDogMjBweDtcbiAgICB2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO1xuICB9XG59XG5cbi52YWxpZGF0ZS1idXR0b24ge1xuICBtYXJnaW4tYm90dG9tOiAxNnB4O1xuXG4gIG1hdC1pY29uIHtcbiAgICBtYXJnaW4tcmlnaHQ6IDhweDtcbiAgfVxufVxuXG4udmFsaWRhdGlvbi1yZXN1bHQge1xuICBkaXNwbGF5OiBmbGV4O1xuICBhbGlnbi1pdGVtczogY2VudGVyO1xuICBnYXA6IDhweDtcbiAgcGFkZGluZzogMTJweDtcbiAgYm9yZGVyLXJhZGl1czogNHB4O1xuICBtYXJnaW4tYm90dG9tOiAxNnB4O1xuXG4gICYuc3VjY2VzcyB7XG4gICAgYmFja2dyb3VuZC1jb2xvcjogdmFyKC0tbWRlLXN1Y2Nlc3MtYmcpO1xuICAgIGNvbG9yOiB2YXIoLS1tZGUtc3VjY2Vzcy1mZyk7XG5cbiAgICBtYXQtaWNvbiB7XG4gICAgICBjb2xvcjogdmFyKC0tbWRlLXN1Y2Nlc3MtZmcpO1xuICAgIH1cbiAgfVxuXG4gICYud2FybmluZyB7XG4gICAgYmFja2dyb3VuZC1jb2xvcjogdmFyKC0tbWRlLXdhcm5pbmctYmcpO1xuICAgIGNvbG9yOiB2YXIoLS1tZGUtd2FybmluZy1mZyk7XG5cbiAgICBtYXQtaWNvbiB7XG4gICAgICBjb2xvcjogdmFyKC0tbWRlLWljb24tYWNjZW50LW9yYW5nZSk7XG4gICAgfVxuICB9XG5cbiAgJi5lcnJvciB7XG4gICAgYmFja2dyb3VuZC1jb2xvcjogdmFyKC0tbWRlLWVycm9yLWJnKTtcbiAgICBjb2xvcjogdmFyKC0tbWRlLWVycm9yLWZnKTtcblxuICAgIG1hdC1pY29uIHtcbiAgICAgIGNvbG9yOiB2YXIoLS1tZGUtZXJyb3ItZmcpO1xuICAgIH1cbiAgfVxufVxuXG4ub3B0aW9ucyB7XG4gIG1hcmdpbjogMjBweCAwO1xuXG4gIG1hdC1jaGVja2JveCB7XG4gICAgZGlzcGxheTogYmxvY2s7XG4gICAgbWFyZ2luLWJvdHRvbTogMTJweDtcbiAgfVxufVxuXG4uYWR2YW5jZWQtcGFuZWwge1xuICBtYXJnaW46IDE2cHggMDtcbiAgYm94LXNoYWRvdzogbm9uZSAhaW1wb3J0YW50O1xuICBib3JkZXI6IDFweCBzb2xpZCB2YXIoLS1tZGUtYm9yZGVyLWNvbG9yKTtcblxuICBtYXQtcGFuZWwtdGl0bGUge1xuICAgIGRpc3BsYXk6IGZsZXg7XG4gICAgYWxpZ24taXRlbXM6IGNlbnRlcjtcbiAgICBnYXA6IDhweDtcbiAgICBmb250LXNpemU6IDAuOTVlbTtcblxuICAgIG1hdC1pY29uIHtcbiAgICAgIGZvbnQtc2l6ZTogMjBweDtcbiAgICAgIGhlaWdodDogMjBweDtcbiAgICAgIHdpZHRoOiAyMHB4O1xuICAgIH1cbiAgfVxufVxuXG4uYWR2YW5jZWQtY29udGVudCB7XG4gIHBhZGRpbmctdG9wOiAxNnB4O1xufVxuXG4uYXV0aC1tZXRob2Qtc2VjdGlvbiB7XG4gIG1hcmdpbi1ib3R0b206IDIwcHg7XG5cbiAgLmZpZWxkLWxhYmVsIHtcbiAgICBkaXNwbGF5OiBibG9jaztcbiAgICBtYXJnaW4tYm90dG9tOiAxMnB4O1xuICAgIGZvbnQtc2l6ZTogMC45ZW07XG4gICAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXNlY29uZGFyeSk7XG4gIH1cblxuICBtYXQtcmFkaW8tZ3JvdXAge1xuICAgIGRpc3BsYXk6IGZsZXg7XG4gICAgZmxleC1kaXJlY3Rpb246IGNvbHVtbjtcbiAgICBnYXA6IDhweDtcbiAgfVxuXG4gIG1hdC1yYWRpby1idXR0b24ge1xuICAgIG1hdC1pY29uIHtcbiAgICAgIG1hcmdpbi1yaWdodDogNHB4O1xuICAgICAgZm9udC1zaXplOiAxOHB4O1xuICAgICAgaGVpZ2h0OiAxOHB4O1xuICAgICAgd2lkdGg6IDE4cHg7XG4gICAgICB2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO1xuICAgIH1cbiAgfVxufVxuXG4uYXV0by1jcmVhdGUtc2VjdGlvbiB7XG4gIG1hcmdpbi10b3A6IDE2cHg7XG5cbiAgbWF0LWRpdmlkZXIge1xuICAgIG1hcmdpbi1ib3R0b206IDE2cHg7XG4gIH1cblxuICBoNCB7XG4gICAgZm9udC1zaXplOiAwLjk1ZW07XG4gICAgZm9udC13ZWlnaHQ6IDUwMDtcbiAgICBjb2xvcjogdmFyKC0tbWRlLXRleHQtcHJpbWFyeSk7XG4gICAgbWFyZ2luOiAwIDAgMTJweCAwO1xuICB9XG59XG5cbi5jcmVhdGUtcmVwby1vcHRpb25zIHtcbiAgbWFyZ2luLXRvcDogMTJweDtcbiAgcGFkZGluZy1sZWZ0OiAyOHB4O1xufVxuXG4udmlzaWJpbGl0eS1vcHRpb24ge1xuICBtYXJnaW46IDEycHggMCAxNnB4IDA7XG5cbiAgbWF0LXJhZGlvLWdyb3VwIHtcbiAgICBkaXNwbGF5OiBmbGV4O1xuICAgIGdhcDogMjRweDtcbiAgfVxuXG4gIG1hdC1yYWRpby1idXR0b24ge1xuICAgIG1hdC1pY29uIHtcbiAgICAgIG1hcmdpbi1yaWdodDogNHB4O1xuICAgICAgZm9udC1zaXplOiAxOHB4O1xuICAgICAgaGVpZ2h0OiAxOHB4O1xuICAgICAgd2lkdGg6IDE4cHg7XG4gICAgICB2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO1xuICAgIH1cbiAgfVxufVxuXG4uZXJyb3ItbWVzc2FnZSB7XG4gIGRpc3BsYXk6IGZsZXg7XG4gIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gIGdhcDogOHB4O1xuICBwYWRkaW5nOiAxMnB4O1xuICBiYWNrZ3JvdW5kLWNvbG9yOiB2YXIoLS1tZGUtZXJyb3ItYmcpO1xuICBib3JkZXItcmFkaXVzOiA0cHg7XG4gIG1hcmdpbi10b3A6IDE2cHg7XG4gIGNvbG9yOiB2YXIoLS1tZGUtZXJyb3ItZmcpO1xuXG4gIG1hdC1pY29uIHtcbiAgICBjb2xvcjogdmFyKC0tbWRlLWVycm9yLWZnKTtcbiAgfVxufVxuXG4uaGVscC1wYW5lbCB7XG4gIG1hcmdpbi10b3A6IDE2cHg7XG4gIGJveC1zaGFkb3c6IG5vbmUgIWltcG9ydGFudDtcbiAgYm9yZGVyOiAxcHggc29saWQgdmFyKC0tbWRlLWJvcmRlci1jb2xvcik7XG5cbiAgbWF0LXBhbmVsLXRpdGxlIHtcbiAgICBkaXNwbGF5OiBmbGV4O1xuICAgIGFsaWduLWl0ZW1zOiBjZW50ZXI7XG4gICAgZ2FwOiA4cHg7XG4gICAgZm9udC1zaXplOiAwLjk1ZW07XG5cbiAgICBtYXQtaWNvbiB7XG4gICAgICBmb250LXNpemU6IDIwcHg7XG4gICAgICBoZWlnaHQ6IDIwcHg7XG4gICAgICB3aWR0aDogMjBweDtcbiAgICB9XG4gIH1cbn1cblxuLmhlbHAtY29udGVudCB7XG4gIHBhZGRpbmctdG9wOiA4cHg7XG5cbiAgaDQge1xuICAgIGZvbnQtc2l6ZTogMC45NWVtO1xuICAgIGZvbnQtd2VpZ2h0OiA1MDA7XG4gICAgY29sb3I6IHZhcigtLW1kZS10ZXh0LXByaW1hcnkpO1xuICAgIG1hcmdpbjogMTZweCAwIDhweCAwO1xuXG4gICAgJjpmaXJzdC1jaGlsZCB7XG4gICAgICBtYXJnaW4tdG9wOiAwO1xuICAgIH1cbiAgfVxuXG4gIHAge1xuICAgIG1hcmdpbjogMDtcbiAgICBjb2xvcjogdmFyKC0tbWRlLXRleHQtc2Vjb25kYXJ5KTtcbiAgICBmb250LXNpemU6IDAuOWVtO1xuICAgIGxpbmUtaGVpZ2h0OiAxLjU7XG4gIH1cbn1cblxubWF0LWRpYWxvZy1jb250ZW50IHtcbiAgcGFkZGluZzogMCAyNHB4ICFpbXBvcnRhbnQ7XG4gIG1heC1oZWlnaHQ6IDcwdmg7XG59XG5cbm1hdC1kaWFsb2ctYWN0aW9ucyB7XG4gIHBhZGRpbmc6IDE2cHggMjRweCAhaW1wb3J0YW50O1xuXG4gIG1hdC1zcGlubmVyIHtcbiAgICB2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO1xuICB9XG59XG5cbi8vIENsYXNzaSBwZXIgaSBjb2xvcmkgc3Bvc3RhdGkgZGFnbGkgc3RpbGkgaW5saW5lIGRlbCB0ZW1wbGF0ZVxuLnN1ZmZpeC1pY29uLXZhbGlkIHtcbiAgY29sb3I6IHZhcigtLW1kZS1zdWNjZXNzLWZnKTtcbn1cblxuLnN1ZmZpeC1pY29uLWludmFsaWQge1xuICBjb2xvcjogdmFyKC0tbWRlLWVycm9yLWZnKTtcbn1cblxuLmxpbmstYWNjZW50IHtcbiAgY29sb3I6IHZhcigtLW1kZS1hY2NlbnQtcHJpbWFyeSk7XG59XG5cbi8vIC0tLSBzcHJpbnQgw4LCq3VuIHNvbG8gbWVjY2FuaXNtbyBkaSBhdXRlbnRpY2F6aW9uZcOCwrs6IGwnZXJyb3JlIGRpIGdpdCBjb3PDg8KsIGNvbSfDg8KoLCBlIGwnaW5kaWNhemlvbmVcbi5maWVsZC1sYWJlbCB7XG4gIGRpc3BsYXk6IGJsb2NrO1xuICBtYXJnaW46IDhweCAwIDRweDtcbiAgZm9udC1zaXplOiAxMnB4O1xuICBmb250LXdlaWdodDogNTAwO1xuICBvcGFjaXR5OiAwLjg1O1xufVxuXG4uZ2l0LWVycm9yIHtcbiAgbWFyZ2luOiA4cHggMDtcbiAgcGFkZGluZzogMTBweCAxMnB4O1xuICBib3JkZXItbGVmdDogM3B4IHNvbGlkICNkMzJmMmY7XG4gIGJhY2tncm91bmQ6IHJnYmEoMjExLCA0NywgNDcsIDAuMDYpO1xuICBib3JkZXItcmFkaXVzOiA0cHg7XG5cbiAgcHJlIHtcbiAgICBtYXJnaW46IDA7XG4gICAgd2hpdGUtc3BhY2U6IHByZS13cmFwO1xuICAgIHdvcmQtYnJlYWs6IGJyZWFrLXdvcmQ7XG4gICAgZm9udC1zaXplOiAxMnB4O1xuICAgIGZvbnQtZmFtaWx5OiAnSmV0QnJhaW5zIE1vbm8nLCAnRmlyYSBDb2RlJywgbW9ub3NwYWNlO1xuICB9XG5cbiAgLmxvZ2luLWhpbnQge1xuICAgIGRpc3BsYXk6IGZsZXg7XG4gICAgYWxpZ24taXRlbXM6IGZsZXgtc3RhcnQ7XG4gICAgZ2FwOiA4cHg7XG4gICAgbWFyZ2luOiAxMHB4IDAgMDtcbiAgICBmb250LXNpemU6IDEzcHg7XG5cbiAgICBtYXQtaWNvbiB7IGZvbnQtc2l6ZTogMThweDsgd2lkdGg6IDE4cHg7IGhlaWdodDogMThweDsgbWFyZ2luLXRvcDogMXB4OyB9XG4gIH1cbn1cbiJdLCJzb3VyY2VSb290IjoiIn0= */"]
    });
  }
}

/***/ }),

/***/ 7515:
/*!******************************************************************************!*\
  !*** ./src/app/git/dialogs/new-branch-dialog/new-branch-dialog.component.ts ***!
  \******************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "NewBranchDialogComponent": () => (/* binding */ NewBranchDialogComponent)
/* harmony export */ });
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _services_gitservice_service__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ../../services/gitservice.service */ 7224);
/* harmony import */ var _signalR_services_server_messages_service__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! ../../../signalR/services/server-messages.service */ 8635);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @angular/material/legacy-form-field */ 1204);
/* harmony import */ var _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! @angular/material/legacy-input */ 2044);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_10__ = __webpack_require__(/*! @angular/material/legacy-progress-spinner */ 7578);
/* harmony import */ var _angular_forms__WEBPACK_IMPORTED_MODULE_11__ = __webpack_require__(/*! @angular/forms */ 2508);
/* harmony import */ var _components_git_repo_picker_git_repo_picker_component__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! ../../components/git-repo-picker/git-repo-picker.component */ 346);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_12__ = __webpack_require__(/*! @ngx-translate/core */ 8699);














function NewBranchDialogComponent_app_git_repo_picker_6_Template(rf, ctx) {
  if (rf & 1) {
    const _r8 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "app-git-repo-picker", 10);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("selectedChange", function NewBranchDialogComponent_app_git_repo_picker_6_Template_app_git_repo_picker_selectedChange_0_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r8);
      const ctx_r7 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r7.selectRepo($event));
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r0 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("repos", ctx_r0.repos)("selected", ctx_r0.activeRepo)("disabled", ctx_r0.loading || ctx_r0.creating || !!ctx_r0.result);
  }
}
function NewBranchDialogComponent_div_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "div", 11);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelement"](1, "mat-spinner", 12);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
}
function NewBranchDialogComponent_ng_container_8_p_1_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 18)(1, "mat-icon", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2, "block");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r9 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", ctx_r9.preview.blocker, "");
  }
}
const _c0 = function (a0, a1) {
  return {
    branch: a0,
    sha: a1
  };
};
function NewBranchDialogComponent_ng_container_8_ng_container_3_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const ctx_r10 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind2"](2, 1, "NEW_BRANCH.FROM_BRANCH", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpureFunction2"](4, _c0, ctx_r10.preview.currentBranch, ctx_r10.preview.headShort)), " ");
  }
}
const _c1 = function (a0) {
  return {
    sha: a0
  };
};
function NewBranchDialogComponent_ng_container_8_ng_container_4_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const ctx_r11 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind2"](2, 1, "NEW_BRANCH.FROM_DETACHED", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpureFunction1"](4, _c1, ctx_r11.preview.headShort)), " ");
  }
}
const _c2 = function (a0) {
  return {
    count: a0
  };
};
function NewBranchDialogComponent_ng_container_8_span_5_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r12 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind2"](2, 1, "NEW_BRANCH.WITH_UNPUBLISHED", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpureFunction1"](4, _c2, ctx_r12.preview.unpublishedCommits)), " ");
  }
}
function NewBranchDialogComponent_ng_container_8_section_11_li_5_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const f_r18 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](f_r18);
  }
}
function NewBranchDialogComponent_ng_container_8_section_11_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "section")(1, "h3");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](4, "ul", 20);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](5, NewBranchDialogComponent_ng_container_8_section_11_li_5_Template, 2, 1, "li", 21);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](6, "p", 22);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](7);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](8, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r13 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind2"](3, 3, "NEW_BRANCH.CARRIED", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpureFunction1"](8, _c2, ctx_r13.preview.carriedFiles.length)));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngForOf", ctx_r13.preview.carriedFiles);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](8, 6, "NEW_BRANCH.CARRIED_NOTE"));
  }
}
function NewBranchDialogComponent_ng_container_8_p_12_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 22);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 1, "NEW_BRANCH.NOTHING_OPEN"));
  }
}
function NewBranchDialogComponent_ng_container_8_p_13_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 22);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 1, "NEW_BRANCH.SUBMODULES"));
  }
}
function NewBranchDialogComponent_ng_container_8_p_14_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 22);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](2, 1, "NEW_BRANCH.NO_ORIGIN"));
  }
}
function NewBranchDialogComponent_ng_container_8_Template(rf, ctx) {
  if (rf & 1) {
    const _r20 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](1, NewBranchDialogComponent_ng_container_8_p_1_Template, 4, 1, "p", 5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](2, "p", 13);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](3, NewBranchDialogComponent_ng_container_8_ng_container_3_Template, 3, 7, "ng-container", 4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](4, NewBranchDialogComponent_ng_container_8_ng_container_4_Template, 3, 6, "ng-container", 4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](5, NewBranchDialogComponent_ng_container_8_span_5_Template, 3, 6, "span", 4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](6, "label", 14);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](7);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](8, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](9, "mat-form-field", 15)(10, "input", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("ngModelChange", function NewBranchDialogComponent_ng_container_8_Template_input_ngModelChange_10_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r20);
      const ctx_r19 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r19.name = $event);
    })("keyup.enter", function NewBranchDialogComponent_ng_container_8_Template_input_keyup_enter_10_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r20);
      const ctx_r21 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r21.create());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](11, NewBranchDialogComponent_ng_container_8_section_11_Template, 9, 10, "section", 4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](12, NewBranchDialogComponent_ng_container_8_p_12_Template, 3, 3, "p", 17);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](13, NewBranchDialogComponent_ng_container_8_p_13_Template, 3, 3, "p", 17);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](14, NewBranchDialogComponent_ng_container_8_p_14_Template, 3, 3, "p", 17);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const ctx_r2 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r2.preview.blocker);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r2.preview.currentBranch);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", !ctx_r2.preview.currentBranch);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r2.preview.unpublishedCommits > 0);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](8, 10, "NEW_BRANCH.NAME"));
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngModel", ctx_r2.name);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r2.preview.carriedFiles.length);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", !ctx_r2.preview.carriedFiles.length);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r2.preview.hasSubmodules);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", !ctx_r2.preview.hasOrigin);
  }
}
function NewBranchDialogComponent_p_9_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 18)(1, "mat-icon", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2, "error_outline");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r3 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", ctx_r3.error, "");
  }
}
function NewBranchDialogComponent_ng_container_10_p_6_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 23)(1, "mat-icon", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2, "cloud_done");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](4, 1, "NEW_BRANCH.PUBLISHED"), "");
  }
}
function NewBranchDialogComponent_ng_container_10_p_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 18)(1, "mat-icon", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2, "cloud_off");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r23 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", ctx_r23.result.publishProblem, "");
  }
}
function NewBranchDialogComponent_ng_container_10_ul_8_li_1_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const n_r27 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](n_r27);
  }
}
function NewBranchDialogComponent_ng_container_10_ul_8_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "ul", 26);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](1, NewBranchDialogComponent_ng_container_10_ul_8_li_1_Template, 2, 1, "li", 21);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r24 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngForOf", ctx_r24.result.notes);
  }
}
function NewBranchDialogComponent_ng_container_10_p_9_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "p", 22);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r25 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind2"](2, 1, "NEW_BRANCH.CARRIED_DONE", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpureFunction1"](4, _c2, ctx_r25.result.carriedFiles.length)));
  }
}
const _c3 = function (a0) {
  return {
    branch: a0
  };
};
function NewBranchDialogComponent_ng_container_10_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](1, "p", 23)(2, "mat-icon", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3, "check_circle");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](6, NewBranchDialogComponent_ng_container_10_p_6_Template, 5, 3, "p", 24);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](7, NewBranchDialogComponent_ng_container_10_p_7_Template, 4, 1, "p", 5);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](8, NewBranchDialogComponent_ng_container_10_ul_8_Template, 2, 1, "ul", 25);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](9, NewBranchDialogComponent_ng_container_10_p_9_Template, 3, 6, "p", 17);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const ctx_r4 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind2"](5, 5, "NEW_BRANCH.CREATED", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpureFunction1"](8, _c3, ctx_r4.result.branch)), "");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r4.result.published);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", !ctx_r4.result.published && ctx_r4.result.publishProblem);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r4.result.notes == null ? null : ctx_r4.result.notes.length);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r4.result.carriedFiles == null ? null : ctx_r4.result.carriedFiles.length);
  }
}
function NewBranchDialogComponent_button_15_Template(rf, ctx) {
  if (rf & 1) {
    const _r29 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "button", 27);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function NewBranchDialogComponent_button_15_Template_button_click_0_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r29);
      const ctx_r28 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r28.publish());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2, "cloud_upload");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r5 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("disabled", ctx_r5.publishing);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](4, 2, "NEW_BRANCH.PUBLISH"), " ");
  }
}
function NewBranchDialogComponent_button_16_mat_spinner_1_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelement"](0, "mat-spinner", 30);
  }
}
function NewBranchDialogComponent_button_16_Template(rf, ctx) {
  if (rf & 1) {
    const _r32 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "button", 28);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function NewBranchDialogComponent_button_16_Template_button_click_0_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵrestoreView"](_r32);
      const ctx_r31 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵresetView"](ctx_r31.create());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](1, NewBranchDialogComponent_button_16_mat_spinner_1_Template, 1, 0, "mat-spinner", 29);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r6 = _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("disabled", !ctx_r6.canCreate);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx_r6.creating);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](3, 3, (ctx_r6.preview == null ? null : ctx_r6.preview.hasOrigin) ? "NEW_BRANCH.CREATE_AND_PUBLISH" : "NEW_BRANCH.CREATE"), " ");
  }
}
/**
 * «Nuovo ramo» (sprint 2026-11-25-Nuovo-Ramo-E-Lavoro-All-Agente, A2): dice da dove parte il ramo, quali commit non
 * pubblicati e quali file non registrati vengono con te, poi lo crea, ci passa sopra e lo pubblica. Se la pubblicazione non
 * riesce il ramo c'è lo stesso: lo si dice, e «Pubblica» la rifà. Chiude con true se un ramo è stato creato.
 */
class NewBranchDialogComponent {
  constructor(dialogRef, data, git, serverMessages, cd) {
    this.dialogRef = dialogRef;
    this.data = data;
    this.git = git;
    this.serverMessages = serverMessages;
    this.cd = cd;
    this.repos = [];
    this.activeRepo = null;
    this.preview = null;
    this.name = '';
    this.loading = false;
    this.creating = false;
    this.publishing = false;
    this.error = null;
    this.result = null;
  }
  ngOnInit() {
    this.repos = this.data.repos || [];
    this.activeRepo = this.repos.find(r => r.isRoot) || this.repos[0] || null;
    this.load();
  }
  selectRepo(repo) {
    this.activeRepo = repo;
    this.load();
  }
  load() {
    if (!this.activeRepo) return;
    this.loading = true;
    this.error = null;
    this.preview = null;
    this.git.newBranchPreview(this.activeRepo.path).subscribe({
      next: p => {
        this.preview = p;
        if (!this.name) this.name = p.suggestedPrefix;
        this.loading = false;
        this.cd.detectChanges();
      },
      error: err => {
        // Senza l'anteprima non si sa che cosa viene con te: non si crea alla cieca.
        this.error = err?.error?.error || err?.message || String(err);
        this.loading = false;
        this.cd.detectChanges();
      }
    });
  }
  get canCreate() {
    const n = this.name.trim();
    return !!this.preview && !this.preview.blocker && !this.loading && !this.creating && !this.result && n.length > 0 && n !== this.preview.suggestedPrefix;
  }
  create() {
    if (!this.canCreate || !this.activeRepo) return;
    this.creating = true;
    this.error = null;
    this.git.createNewBranch(this.activeRepo.path, this.name.trim(), this.serverMessages.connectionId).subscribe({
      next: r => {
        this.result = r;
        this.creating = false;
        this.cd.detectChanges();
      },
      error: err => {
        this.error = err?.error?.error || err?.message || String(err);
        this.creating = false;
        this.cd.detectChanges();
      }
    });
  }
  publish() {
    if (!this.result?.branch || !this.activeRepo) return;
    this.publishing = true;
    this.git.publishNewBranch(this.activeRepo.path, this.result.branch).subscribe({
      next: r => {
        this.result = {
          ...this.result,
          published: r.published,
          publishProblem: r.publishProblem
        };
        this.publishing = false;
        this.cd.detectChanges();
      },
      error: err => {
        this.result = {
          ...this.result,
          publishProblem: err?.error?.error || err?.message || String(err)
        };
        this.publishing = false;
        this.cd.detectChanges();
      }
    });
  }
  close() {
    this.dialogRef.close(!!this.result?.created);
  }
  static {
    this.ɵfac = function NewBranchDialogComponent_Factory(t) {
      return new (t || NewBranchDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MAT_LEGACY_DIALOG_DATA), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_services_gitservice_service__WEBPACK_IMPORTED_MODULE_0__.GITService), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_signalR_services_server_messages_service__WEBPACK_IMPORTED_MODULE_1__.MdServerMessagesService), _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdirectiveInject"](_angular_core__WEBPACK_IMPORTED_MODULE_3__.ChangeDetectorRef));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdefineComponent"]({
      type: NewBranchDialogComponent,
      selectors: [["app-new-branch-dialog"]],
      decls: 17,
      vars: 15,
      consts: [["mat-dialog-title", ""], [1, "nb-content"], [3, "repos", "selected", "disabled", "selectedChange", 4, "ngIf"], ["class", "nb-center", 4, "ngIf"], [4, "ngIf"], ["class", "nb-problem", 4, "ngIf"], ["align", "end"], ["mat-button", "", 3, "disabled", "click"], ["mat-stroked-button", "", 3, "disabled", "click", 4, "ngIf"], ["mat-flat-button", "", "color", "primary", 3, "disabled", "click", 4, "ngIf"], [3, "repos", "selected", "disabled", "selectedChange"], [1, "nb-center"], ["diameter", "28"], [1, "nb-base"], ["for", "newBranchName", 1, "nb-label"], ["appearance", "outline", 1, "nb-name"], ["matInput", "", "id", "newBranchName", "cdkFocusInitial", "", "autocomplete", "off", 3, "ngModel", "ngModelChange", "keyup.enter"], ["class", "nb-muted", 4, "ngIf"], [1, "nb-problem"], ["inline", ""], [1, "nb-files"], [4, "ngFor", "ngForOf"], [1, "nb-muted"], [1, "nb-ok"], ["class", "nb-ok", 4, "ngIf"], ["class", "nb-notes", 4, "ngIf"], [1, "nb-notes"], ["mat-stroked-button", "", 3, "disabled", "click"], ["mat-flat-button", "", "color", "primary", 3, "disabled", "click"], ["diameter", "16", "class", "nb-inline-spinner", 4, "ngIf"], ["diameter", "16", 1, "nb-inline-spinner"]],
      template: function NewBranchDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](0, "h2", 0)(1, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](2, "add");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](4, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](5, "mat-dialog-content", 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](6, NewBranchDialogComponent_app_git_repo_picker_6_Template, 1, 3, "app-git-repo-picker", 2);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](7, NewBranchDialogComponent_div_7_Template, 2, 0, "div", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](8, NewBranchDialogComponent_ng_container_8_Template, 15, 12, "ng-container", 4);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](9, NewBranchDialogComponent_p_9_Template, 4, 1, "p", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](10, NewBranchDialogComponent_ng_container_10_Template, 10, 10, "ng-container", 4);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementStart"](11, "mat-dialog-actions", 6)(12, "button", 7);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵlistener"]("click", function NewBranchDialogComponent_Template_button_click_12_listener() {
            return ctx.close();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtext"](13);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipe"](14, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](15, NewBranchDialogComponent_button_15_Template, 5, 4, "button", 8);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtemplate"](16, NewBranchDialogComponent_button_16_Template, 4, 5, "button", 9);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵelementEnd"]();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate2"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](4, 11, "NEW_BRANCH.TITLE"), " ", ctx.data.projectName ? "- " + ctx.data.projectName : "", "\n");
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.repos.length > 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.loading);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.preview && !ctx.result);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.error);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.result);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("disabled", ctx.creating || ctx.publishing);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵpipeBind1"](14, 13, "COMMON.CLOSE"));
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", ctx.result && !ctx.result.published && (ctx.preview == null ? null : ctx.preview.hasOrigin));
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵproperty"]("ngIf", !ctx.result);
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_5__.NgForOf, _angular_common__WEBPACK_IMPORTED_MODULE_5__.NgIf, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_6__.MatLegacyFormField, _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_7__.MatLegacyInput, _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_8__.MatLegacyButton, _angular_material_icon__WEBPACK_IMPORTED_MODULE_9__.MatIcon, _angular_material_legacy_progress_spinner__WEBPACK_IMPORTED_MODULE_10__.MatLegacyProgressSpinner, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_4__.MatLegacyDialogActions, _angular_forms__WEBPACK_IMPORTED_MODULE_11__.DefaultValueAccessor, _angular_forms__WEBPACK_IMPORTED_MODULE_11__.NgControlStatus, _angular_forms__WEBPACK_IMPORTED_MODULE_11__.NgModel, _components_git_repo_picker_git_repo_picker_component__WEBPACK_IMPORTED_MODULE_2__.GitRepoPickerComponent, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_12__.TranslatePipe],
      styles: [".nb-content[_ngcontent-%COMP%] {\n  min-width: 480px;\n}\n\n.nb-center[_ngcontent-%COMP%] {\n  display: flex;\n  justify-content: center;\n  padding: 16px 0;\n}\n\n.nb-label[_ngcontent-%COMP%] {\n  display: block;\n  margin-top: 8px;\n  font-weight: 500;\n}\n\n.nb-name[_ngcontent-%COMP%] {\n  width: 100%;\n}\n\n.nb-files[_ngcontent-%COMP%] {\n  max-height: 180px;\n  overflow: auto;\n  font-family: monospace;\n  font-size: 12px;\n  -webkit-user-select: text;\n          user-select: text;\n}\n\n.nb-muted[_ngcontent-%COMP%] {\n  opacity: 0.75;\n}\n\n.nb-problem[_ngcontent-%COMP%] {\n  color: var(--mat-sys-error, #b3261e);\n}\n\n.nb-ok[_ngcontent-%COMP%] {\n  color: #2e7d32;\n  font-weight: 500;\n}\n\n.nb-inline-spinner[_ngcontent-%COMP%] {\n  display: inline-block;\n  margin-right: 6px;\n  vertical-align: middle;\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvZ2l0L2RpYWxvZ3MvbmV3LWJyYW5jaC1kaWFsb2cvbmV3LWJyYW5jaC1kaWFsb2cuY29tcG9uZW50LnNjc3MiXSwibmFtZXMiOltdLCJtYXBwaW5ncyI6IkFBQUE7RUFBYyxnQkFBQTtBQUVkOztBQURBO0VBQWEsYUFBQTtFQUFlLHVCQUFBO0VBQXlCLGVBQUE7QUFPckQ7O0FBTkE7RUFBWSxjQUFBO0VBQWdCLGVBQUE7RUFBaUIsZ0JBQUE7QUFZN0M7O0FBWEE7RUFBVyxXQUFBO0FBZVg7O0FBZEE7RUFBWSxpQkFBQTtFQUFtQixjQUFBO0VBQWdCLHNCQUFBO0VBQXdCLGVBQUE7RUFBaUIseUJBQUE7VUFBQSxpQkFBQTtBQXNCeEY7O0FBckJBO0VBQVksYUFBQTtBQXlCWjs7QUF4QkE7RUFBYyxvQ0FBQTtBQTRCZDs7QUEzQkE7RUFBUyxjQUFBO0VBQWdCLGdCQUFBO0FBZ0N6Qjs7QUEvQkE7RUFBcUIscUJBQUE7RUFBdUIsaUJBQUE7RUFBbUIsc0JBQUE7QUFxQy9EIiwic291cmNlc0NvbnRlbnQiOlsiLm5iLWNvbnRlbnQgeyBtaW4td2lkdGg6IDQ4MHB4OyB9XG4ubmItY2VudGVyIHsgZGlzcGxheTogZmxleDsganVzdGlmeS1jb250ZW50OiBjZW50ZXI7IHBhZGRpbmc6IDE2cHggMDsgfVxuLm5iLWxhYmVsIHsgZGlzcGxheTogYmxvY2s7IG1hcmdpbi10b3A6IDhweDsgZm9udC13ZWlnaHQ6IDUwMDsgfVxuLm5iLW5hbWUgeyB3aWR0aDogMTAwJTsgfVxuLm5iLWZpbGVzIHsgbWF4LWhlaWdodDogMTgwcHg7IG92ZXJmbG93OiBhdXRvOyBmb250LWZhbWlseTogbW9ub3NwYWNlOyBmb250LXNpemU6IDEycHg7IHVzZXItc2VsZWN0OiB0ZXh0OyB9XG4ubmItbXV0ZWQgeyBvcGFjaXR5OiAwLjc1OyB9XG4ubmItcHJvYmxlbSB7IGNvbG9yOiB2YXIoLS1tYXQtc3lzLWVycm9yLCAjYjMyNjFlKTsgfVxuLm5iLW9rIHsgY29sb3I6ICMyZTdkMzI7IGZvbnQtd2VpZ2h0OiA1MDA7IH1cbi5uYi1pbmxpbmUtc3Bpbm5lciB7IGRpc3BsYXk6IGlubGluZS1ibG9jazsgbWFyZ2luLXJpZ2h0OiA2cHg7IHZlcnRpY2FsLWFsaWduOiBtaWRkbGU7IH1cbiJdLCJzb3VyY2VSb290IjoiIn0= */"]
    });
  }
}

/***/ }),

/***/ 1312:
/*!***********************************!*\
  !*** ./src/app/git/git.module.ts ***!
  \***********************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "GitModule": () => (/* binding */ GitModule)
/* harmony export */ });
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_11__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _components_git_messages_git_messages_component__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ./components/git-messages/git-messages.component */ 2055);
/* harmony import */ var _components_git_repo_picker_git_repo_picker_component__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! ./components/git-repo-picker/git-repo-picker.component */ 346);
/* harmony import */ var _dialogs_commit_message_dialog_commit_message_dialog_component__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! ./dialogs/commit-message-dialog/commit-message-dialog.component */ 4386);
/* harmony import */ var _dialogs_git_history_dialog_git_history_dialog_component__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! ./dialogs/git-history-dialog/git-history-dialog.component */ 9497);
/* harmony import */ var _dialogs_git_branch_dialog_git_branch_dialog_component__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! ./dialogs/git-branch-dialog/git-branch-dialog.component */ 6235);
/* harmony import */ var _dialogs_git_setup_remote_generic_dialog_git_setup_remote_generic_dialog_component__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! ./dialogs/git-setup-remote-generic-dialog/git-setup-remote-generic-dialog.component */ 8995);
/* harmony import */ var _dialogs_git_init_wizard_git_init_wizard_dialog_component__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! ./dialogs/git-init-wizard/git-init-wizard-dialog.component */ 5855);
/* harmony import */ var _dialogs_git_add_submodule_dialog_git_add_submodule_dialog_component__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! ./dialogs/git-add-submodule-dialog/git-add-submodule-dialog.component */ 9349);
/* harmony import */ var _shared_material_module__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! ../shared/material.module */ 4872);
/* harmony import */ var _angular_forms__WEBPACK_IMPORTED_MODULE_12__ = __webpack_require__(/*! @angular/forms */ 2508);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_13__ = __webpack_require__(/*! @ngx-translate/core */ 8699);
/* harmony import */ var _dialogs_new_branch_dialog_new_branch_dialog_component__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! ./dialogs/new-branch-dialog/new-branch-dialog.component */ 7515);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_10__ = __webpack_require__(/*! @angular/core */ 2560);














class GitModule {
  static {
    this.ɵfac = function GitModule_Factory(t) {
      return new (t || GitModule)();
    };
  }
  static {
    this.ɵmod = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_10__["ɵɵdefineNgModule"]({
      type: GitModule
    });
  }
  static {
    this.ɵinj = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_10__["ɵɵdefineInjector"]({
      imports: [_angular_common__WEBPACK_IMPORTED_MODULE_11__.CommonModule, _shared_material_module__WEBPACK_IMPORTED_MODULE_8__.MaterialModule, _angular_forms__WEBPACK_IMPORTED_MODULE_12__.FormsModule, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_13__.TranslateModule]
    });
  }
}
(function () {
  (typeof ngJitMode === "undefined" || ngJitMode) && _angular_core__WEBPACK_IMPORTED_MODULE_10__["ɵɵsetNgModuleScope"](GitModule, {
    declarations: [_components_git_messages_git_messages_component__WEBPACK_IMPORTED_MODULE_0__.GitMessagesComponent, _components_git_repo_picker_git_repo_picker_component__WEBPACK_IMPORTED_MODULE_1__.GitRepoPickerComponent, _dialogs_commit_message_dialog_commit_message_dialog_component__WEBPACK_IMPORTED_MODULE_2__.CommitMessageDialogComponent, _dialogs_git_history_dialog_git_history_dialog_component__WEBPACK_IMPORTED_MODULE_3__.GitHistoryDialogComponent, _dialogs_git_branch_dialog_git_branch_dialog_component__WEBPACK_IMPORTED_MODULE_4__.GitBranchDialogComponent, _dialogs_new_branch_dialog_new_branch_dialog_component__WEBPACK_IMPORTED_MODULE_9__.NewBranchDialogComponent, _dialogs_git_setup_remote_generic_dialog_git_setup_remote_generic_dialog_component__WEBPACK_IMPORTED_MODULE_5__.GitSetupRemoteGenericDialogComponent, _dialogs_git_init_wizard_git_init_wizard_dialog_component__WEBPACK_IMPORTED_MODULE_6__.GitInitWizardDialogComponent, _dialogs_git_add_submodule_dialog_git_add_submodule_dialog_component__WEBPACK_IMPORTED_MODULE_7__.GitAddSubmoduleDialogComponent],
    imports: [_angular_common__WEBPACK_IMPORTED_MODULE_11__.CommonModule, _shared_material_module__WEBPACK_IMPORTED_MODULE_8__.MaterialModule, _angular_forms__WEBPACK_IMPORTED_MODULE_12__.FormsModule, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_13__.TranslateModule],
    exports: [_dialogs_commit_message_dialog_commit_message_dialog_component__WEBPACK_IMPORTED_MODULE_2__.CommitMessageDialogComponent, _dialogs_git_history_dialog_git_history_dialog_component__WEBPACK_IMPORTED_MODULE_3__.GitHistoryDialogComponent, _dialogs_git_branch_dialog_git_branch_dialog_component__WEBPACK_IMPORTED_MODULE_4__.GitBranchDialogComponent, _dialogs_new_branch_dialog_new_branch_dialog_component__WEBPACK_IMPORTED_MODULE_9__.NewBranchDialogComponent, _dialogs_git_setup_remote_generic_dialog_git_setup_remote_generic_dialog_component__WEBPACK_IMPORTED_MODULE_5__.GitSetupRemoteGenericDialogComponent, _dialogs_git_init_wizard_git_init_wizard_dialog_component__WEBPACK_IMPORTED_MODULE_6__.GitInitWizardDialogComponent, _dialogs_git_add_submodule_dialog_git_add_submodule_dialog_component__WEBPACK_IMPORTED_MODULE_7__.GitAddSubmoduleDialogComponent]
  });
})();

/***/ }),

/***/ 3601:
/*!***********************************************!*\
  !*** ./src/app/git/models/git-init.models.ts ***!
  \***********************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "GITIGNORE_TEMPLATES": () => (/* binding */ GITIGNORE_TEMPLATES)
/* harmony export */ });
/**
 * Available .gitignore templates
 */
const GITIGNORE_TEMPLATES = [{
  value: 'mdexplorer',
  label: 'MdExplorer (Default)',
  description: 'Ignores .md/, database files, logs, and temporary files'
}, {
  value: 'node',
  label: 'Node.js',
  description: 'Ignores node_modules/, npm logs, build outputs, and .env files'
}, {
  value: 'python',
  label: 'Python',
  description: 'Ignores __pycache__/, virtual environments, and distribution files'
}, {
  value: 'csharp',
  label: '.NET / C#',
  description: 'Ignores bin/, obj/, Visual Studio files, and build outputs'
}, {
  value: 'none',
  label: 'None',
  description: 'Creates an empty .gitignore file'
}];

/***/ }),

/***/ 3204:
/*!***************************************************!*\
  !*** ./src/app/git/models/remote-setup.models.ts ***!
  \***************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "PROVIDER_INFO": () => (/* binding */ PROVIDER_INFO)
/* harmony export */ });
/**
 * Provider display configurations
 */
const PROVIDER_INFO = {
  github: {
    id: 'github',
    name: 'GitHub',
    icon: 'code',
    color: '#24292e'
  },
  gitlab: {
    id: 'gitlab',
    name: 'GitLab',
    icon: 'code',
    color: '#fc6d26'
  },
  bitbucket: {
    id: 'bitbucket',
    name: 'Bitbucket',
    icon: 'cloud',
    color: '#0052cc'
  },
  gitea: {
    id: 'gitea',
    name: 'Gitea',
    icon: 'pets',
    color: '#609926'
  },
  azure: {
    id: 'azure',
    name: 'Azure DevOps',
    icon: 'cloud_queue',
    color: '#0078d4'
  },
  generic: {
    id: 'generic',
    name: 'Git',
    icon: 'source',
    color: '#666666'
  }
};

/***/ }),

/***/ 5215:
/*!*****************************************************************************************************!*\
  !*** ./src/app/md-explorer/components/leave-agent-copy-dialog/leave-agent-copy-dialog.component.ts ***!
  \*****************************************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "CHECK_AGAIN": () => (/* binding */ CHECK_AGAIN),
/* harmony export */   "LeaveAgentCopyDialogComponent": () => (/* binding */ LeaveAgentCopyDialogComponent),
/* harmony export */   "PROCEED_WITHOUT_SAVING": () => (/* binding */ PROCEED_WITHOUT_SAVING)
/* harmony export */ });
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_legacy_checkbox__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @angular/material/legacy-checkbox */ 8469);
/* harmony import */ var _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! @angular/material/legacy-form-field */ 1204);
/* harmony import */ var _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! @angular/material/legacy-input */ 2044);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _angular_forms__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! @angular/forms */ 2508);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! @ngx-translate/core */ 8699);











const _c0 = function (a0) {
  return {
    agent: a0
  };
};
function LeaveAgentCopyDialogComponent_div_0_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "div", 12);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelement"](1, "img", 13);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](2, "div", 14)(3, "div", 15);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](4, "BRIGITTE");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](5, "p", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](6);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](7, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()()();
  }
  if (rf & 2) {
    const ctx_r0 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](6);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind2"](7, 1, ctx_r0.speech, _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpureFunction1"](4, _c0, ctx_r0.agentName)));
  }
}
function LeaveAgentCopyDialogComponent_h2_1_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "h2", 17)(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r1 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx_r1.data.mode === "step" ? "person" : "smart_toy");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind2"](4, 2, ctx_r1.k + ".TITLE", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpureFunction1"](5, _c0, ctx_r1.data.agent)), "\n");
  }
}
function LeaveAgentCopyDialogComponent_ul_3_li_1_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "li")(1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const p_r11 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵclassProp"]("stops", p_r11.stops);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](p_r11.stops ? "block" : "warning");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](p_r11.text);
  }
}
function LeaveAgentCopyDialogComponent_ul_3_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "ul", 18);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](1, LeaveAgentCopyDialogComponent_ul_3_li_1_Template, 5, 4, "li", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r2 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngForOf", ctx_r2.problems);
  }
}
function LeaveAgentCopyDialogComponent_p_4_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "p", 20);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r3 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](2, 1, ctx_r3.k + ".INTRO"));
  }
}
function LeaveAgentCopyDialogComponent_section_5_div_4_li_4_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const f_r16 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](f_r16);
  }
}
function LeaveAgentCopyDialogComponent_section_5_div_4_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "div", 26)(1, "div", 27);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](3, "ul");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](4, LeaveAgentCopyDialogComponent_section_5_div_4_li_4_Template, 2, 1, "li", 28);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const r_r14 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](r_r14.label);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngForOf", r_r14.files);
  }
}
const _c1 = function (a0) {
  return {
    repos: a0
  };
};
function LeaveAgentCopyDialogComponent_section_5_div_11_p_4_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "p", 32);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r17 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind2"](2, 1, "BEFORE_START.IN_NEW_BRANCH_SUBMODULES", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpureFunction1"](4, _c1, ctx_r17.submoduleWork.join(", "))), " ");
  }
}
function LeaveAgentCopyDialogComponent_section_5_div_11_ng_container_5_Template(rf, ctx) {
  if (rf & 1) {
    const _r20 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](1, "p", 32);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](4, "label", 33);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](6, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](7, "mat-form-field", 23)(8, "input", 34);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("ngModelChange", function LeaveAgentCopyDialogComponent_section_5_div_11_ng_container_5_Template_input_ngModelChange_8_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r20);
      const ctx_r19 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](3);
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r19.branchName = $event);
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const ctx_r18 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 3, "BEFORE_START.IN_NEW_BRANCH_HINT"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](6, 5, "BEFORE_START.BRANCH_LABEL"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngModel", ctx_r18.branchName);
  }
}
function LeaveAgentCopyDialogComponent_section_5_div_11_Template(rf, ctx) {
  if (rf & 1) {
    const _r22 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "div", 29)(1, "mat-checkbox", 30);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("ngModelChange", function LeaveAgentCopyDialogComponent_section_5_div_11_Template_mat_checkbox_ngModelChange_1_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r22);
      const ctx_r21 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r21.inNewBranch = $event);
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](4, LeaveAgentCopyDialogComponent_section_5_div_11_p_4_Template, 3, 6, "p", 31);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](5, LeaveAgentCopyDialogComponent_section_5_div_11_ng_container_5_Template, 9, 7, "ng-container", 5);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r13 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngModel", ctx_r13.inNewBranch)("disabled", ctx_r13.submoduleWork.length > 0);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 5, "BEFORE_START.IN_NEW_BRANCH"), " ");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r13.submoduleWork.length);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r13.inNewBranch && !ctx_r13.submoduleWork.length);
  }
}
function LeaveAgentCopyDialogComponent_section_5_Template(rf, ctx) {
  if (rf & 1) {
    const _r24 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "section")(1, "h3");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](4, LeaveAgentCopyDialogComponent_section_5_div_4_Template, 5, 2, "div", 21);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](5, "label", 22);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](6);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](7, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](8, "mat-form-field", 23)(9, "textarea", 24);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("ngModelChange", function LeaveAgentCopyDialogComponent_section_5_Template_textarea_ngModelChange_9_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r24);
      const ctx_r23 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r23.message = $event);
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](10, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](11, LeaveAgentCopyDialogComponent_section_5_div_11_Template, 6, 7, "div", 25);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r4 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 6, ctx_r4.k + ".TO_COMMIT"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngForOf", ctx_r4.data.pending.uncommitted);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](7, 8, ctx_r4.k + ".MESSAGE_LABEL"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngModel", ctx_r4.message)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](10, 10, ctx_r4.k + ".MESSAGE_PLACEHOLDER"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r4.showNewBranch);
  }
}
const _c2 = function (a0, a1) {
  return {
    count: a0,
    label: a1
  };
};
function LeaveAgentCopyDialogComponent_section_6_li_5_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const r_r26 = ctx.$implicit;
    const ctx_r25 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind2"](2, 1, ctx_r25.k + ".COMMITS_OF", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpureFunction2"](4, _c2, r_r26.commits, r_r26.label)), " ");
  }
}
function LeaveAgentCopyDialogComponent_section_6_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "section")(1, "h3");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](4, "ul");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](5, LeaveAgentCopyDialogComponent_section_6_li_5_Template, 3, 7, "li", 28);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r5 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 2, ctx_r5.k + ".TO_PUBLISH"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngForOf", ctx_r5.data.pending.unpublished);
  }
}
function LeaveAgentCopyDialogComponent_p_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "p", 35);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r6 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](2, 1, ctx_r6.k + ".NOTE"));
  }
}
function LeaveAgentCopyDialogComponent_button_12_Template(rf, ctx) {
  if (rf & 1) {
    const _r28 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "button", 36);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function LeaveAgentCopyDialogComponent_button_12_Template_button_click_0_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r28);
      const ctx_r27 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r27.checkAgain());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2, "refresh");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](4, 1, "BRIGITTE.CHECK_AGAIN"), " ");
  }
}
function LeaveAgentCopyDialogComponent_button_13_Template(rf, ctx) {
  if (rf & 1) {
    const _r30 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "button", 37);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function LeaveAgentCopyDialogComponent_button_13_Template_button_click_0_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r30);
      const ctx_r29 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r29.proceedWithoutSaving());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r8 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](2, 1, ctx_r8.hasPending ? "BEFORE_START.PROCEED" : "BRIGITTE.PROCEED"), " ");
  }
}
function LeaveAgentCopyDialogComponent_button_14_Template(rf, ctx) {
  if (rf & 1) {
    const _r32 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "button", 38);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function LeaveAgentCopyDialogComponent_button_14_Template_button_click_0_listener() {
      _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r32);
      const ctx_r31 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r31.authorize());
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](1, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2, "cloud_upload");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](4, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r9 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("disabled", !ctx_r9.canAuthorize);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", ctx_r9.inNewBranch && ctx_r9.showNewBranch && !ctx_r9.submoduleWork.length ? _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](4, 2, "BEFORE_START.CREATE_BRANCH_AND_START") : _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](5, 4, ctx_r9.k + (ctx_r9.hasFiles ? ".COMMIT_AND_PUBLISH" : ".PUBLISH")), " ");
  }
}
/** Con questo valore la finestra dice: procedi senza salvare (solo in modalità 'start'). */
const PROCEED_WITHOUT_SAVING = '\u0000proceed-without-saving';
/** «Ricontrolla»: la persona ha sistemato qualcosa e vuole un nuovo controllo (solo in modalità 'start'). */
const CHECK_AGAIN = '\u0000check-again';
/**
 * L'uscita dalla copia di un agente quando c'è lavoro da salvare: si vede cosa verrà committato e pubblicato,
 * e lo si autorizza con un gesto solo. Chiude con il messaggio del commit (autorizzato) o con null (si resta).
 */
class LeaveAgentCopyDialogComponent {
  constructor(dialogRef, data) {
    this.dialogRef = dialogRef;
    this.data = data;
    /** La casella «nel ramo nuovo». */
    this.inNewBranch = false;
    this.message = '';
    const d = new Date();
    const pad = n => String(n).padStart(2, '0');
    // Dal lancio a mano arriva il nome del file (curatore.agent.md): nel ramo va il nome dell'agente.
    const agent = (data.agent || 'agente').replace(/(\.agent)?\.md$/i, '').toLowerCase().replace(/[^a-z0-9._-]+/g, '-').replace(/^-+|-+$/g, '');
    this.branchName = `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}-${agent || 'agente'}`;
  }
  /** La casella si mostra nel lancio a mano quando c'è lavoro senza commit. */
  get showNewBranch() {
    return this.starting && !!this.data.offerNewBranch && this.hasFiles;
  }
  /**
   * Il ramo nasce solo nel repository del progetto: lavoro aperto o commit non pubblicati dentro un submodule non
   * arriverebbero all'agente, quindi la casella si spegne e dice perché.
   */
  get submoduleWork() {
    const labels = [...this.data.pending.uncommitted.filter(r => !!r.repo).map(r => r.label), ...this.data.pending.unpublished.filter(r => !!r.repo).map(r => r.label)];
    return Array.from(new Set(labels));
  }
  get problems() {
    return this.data.problems || [];
  }
  /** C'è qualcosa da salvare: file senza commit o commit non pubblicati. */
  get hasPending() {
    return this.hasFiles || this.data.pending.unpublished.length > 0;
  }
  /** Quello che dice Brigitte: la cosa più grave per prima. */
  get speech() {
    return this.problems.some(p => p.stops) ? 'BRIGITTE.STOPS' : this.problems.length ? 'BRIGITTE.WARNS' : 'BRIGITTE.UNSAVED';
  }
  /** Dal lancio a mano arriva il nome del file. */
  get agentName() {
    return (this.data.agent || '').replace(/(\.agent)?\.md$/i, '');
  }
  checkAgain() {
    this.dialogRef.close(CHECK_AGAIN);
  }
  get hasFiles() {
    return this.data.pending.uncommitted.length > 0;
  }
  get canAuthorize() {
    if (this.inNewBranch && !this.branchName.trim()) return false;
    return !this.hasFiles || this.message.trim().length > 0;
  }
  authorize() {
    if (!this.canAuthorize) return;
    if (this.inNewBranch && this.showNewBranch && !this.submoduleWork.length) this.dialogRef.close({
      branch: this.branchName.trim(),
      message: this.message.trim()
    });else this.dialogRef.close(this.message.trim());
  }
  stay() {
    this.dialogRef.close(null);
  }
  get starting() {
    return this.data.mode === 'start';
  }
  /** Le chiavi di traduzione dei testi, che cambiano con il motivo per cui la finestra si apre. */
  get k() {
    return this.starting ? 'BEFORE_START' : this.data.mode === 'step' ? 'CLOSE_STEP' : 'LEAVE_COPY';
  }
  proceedWithoutSaving() {
    this.dialogRef.close(PROCEED_WITHOUT_SAVING);
  }
  static {
    this.ɵfac = function LeaveAgentCopyDialogComponent_Factory(t) {
      return new (t || LeaveAgentCopyDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MAT_LEGACY_DIALOG_DATA));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdefineComponent"]({
      type: LeaveAgentCopyDialogComponent,
      selectors: [["app-leave-agent-copy-dialog"]],
      decls: 15,
      vars: 13,
      consts: [["class", "brigitte-head", 4, "ngIf"], ["mat-dialog-title", "", 4, "ngIf"], [1, "leave-copy"], ["class", "launch-problems", 4, "ngIf"], ["class", "leave-copy-intro", 4, "ngIf"], [4, "ngIf"], ["class", "leave-copy-note", 4, "ngIf"], ["align", "end"], ["mat-button", "", 1, "btn-stay-in-copy", 3, "click"], ["mat-stroked-button", "", "class", "btn-check-again", 3, "click", 4, "ngIf"], ["mat-stroked-button", "", "class", "btn-proceed-without-saving", 3, "click", 4, "ngIf"], ["mat-flat-button", "", "color", "primary", "class", "btn-commit-and-publish", 3, "disabled", "click", 4, "ngIf"], [1, "brigitte-head"], ["src", "/assets/brigitte.png", "alt", "Brigitte", "draggable", "false", 1, "brigitte-face"], [1, "brigitte-says"], [1, "brigitte-name"], [1, "brigitte-text"], ["mat-dialog-title", ""], [1, "launch-problems"], [3, "stops", 4, "ngFor", "ngForOf"], [1, "leave-copy-intro"], ["class", "leave-copy-repo", 4, "ngFor", "ngForOf"], ["for", "leaveCopyMessage", 1, "leave-copy-label"], ["appearance", "outline", 1, "leave-copy-message"], ["matInput", "", "id", "leaveCopyMessage", "rows", "2", "cdkFocusInitial", "", 3, "ngModel", "placeholder", "ngModelChange"], ["class", "leave-copy-new-branch", 4, "ngIf"], [1, "leave-copy-repo"], [1, "leave-copy-repo-name"], [4, "ngFor", "ngForOf"], [1, "leave-copy-new-branch"], [1, "btn-in-new-branch", 3, "ngModel", "disabled", "ngModelChange"], ["class", "leave-copy-hint", 4, "ngIf"], [1, "leave-copy-hint"], ["for", "leaveCopyBranch", 1, "leave-copy-label"], ["matInput", "", "id", "leaveCopyBranch", "spellcheck", "false", 3, "ngModel", "ngModelChange"], [1, "leave-copy-note"], ["mat-stroked-button", "", 1, "btn-check-again", 3, "click"], ["mat-stroked-button", "", 1, "btn-proceed-without-saving", 3, "click"], ["mat-flat-button", "", "color", "primary", 1, "btn-commit-and-publish", 3, "disabled", "click"]],
      template: function LeaveAgentCopyDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](0, LeaveAgentCopyDialogComponent_div_0_Template, 8, 6, "div", 0);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](1, LeaveAgentCopyDialogComponent_h2_1_Template, 5, 7, "h2", 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](2, "mat-dialog-content", 2);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](3, LeaveAgentCopyDialogComponent_ul_3_Template, 2, 1, "ul", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](4, LeaveAgentCopyDialogComponent_p_4_Template, 3, 3, "p", 4);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](5, LeaveAgentCopyDialogComponent_section_5_Template, 12, 12, "section", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](6, LeaveAgentCopyDialogComponent_section_6_Template, 6, 4, "section", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](7, LeaveAgentCopyDialogComponent_p_7_Template, 3, 3, "p", 6);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](8, "mat-dialog-actions", 7)(9, "button", 8);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function LeaveAgentCopyDialogComponent_Template_button_click_9_listener() {
            return ctx.stay();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](10);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](11, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](12, LeaveAgentCopyDialogComponent_button_12_Template, 5, 3, "button", 9);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](13, LeaveAgentCopyDialogComponent_button_13_Template, 3, 3, "button", 10);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](14, LeaveAgentCopyDialogComponent_button_14_Template, 6, 6, "button", 11);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx.starting);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", !ctx.starting);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx.problems.length);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", !ctx.starting || ctx.hasPending);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx.hasFiles);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx.data.pending.unpublished.length);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", !ctx.starting || ctx.hasPending);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](11, 11, ctx.k + ".STAY"));
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx.starting && ctx.problems.length);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx.starting);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", !ctx.starting || ctx.hasPending);
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_2__.NgForOf, _angular_common__WEBPACK_IMPORTED_MODULE_2__.NgIf, _angular_material_legacy_checkbox__WEBPACK_IMPORTED_MODULE_3__.MatLegacyCheckbox, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_4__.MatLegacyFormField, _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_5__.MatLegacyInput, _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_6__.MatLegacyButton, _angular_material_icon__WEBPACK_IMPORTED_MODULE_7__.MatIcon, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogActions, _angular_forms__WEBPACK_IMPORTED_MODULE_8__.DefaultValueAccessor, _angular_forms__WEBPACK_IMPORTED_MODULE_8__.NgControlStatus, _angular_forms__WEBPACK_IMPORTED_MODULE_8__.NgModel, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_9__.TranslatePipe],
      styles: ["h2[_ngcontent-%COMP%] {\n  display: flex;\n  align-items: center;\n  gap: 8px;\n}\n\n.leave-copy[_ngcontent-%COMP%] {\n  min-width: 460px;\n  max-width: 640px;\n}\n.leave-copy[_ngcontent-%COMP%]   h3[_ngcontent-%COMP%] {\n  font-size: 13px;\n  font-weight: 600;\n  margin: 14px 0 4px;\n}\n.leave-copy[_ngcontent-%COMP%]   ul[_ngcontent-%COMP%] {\n  margin: 2px 0 8px;\n  padding-left: 20px;\n  max-height: 160px;\n  overflow: auto;\n}\n.leave-copy[_ngcontent-%COMP%]   li[_ngcontent-%COMP%] {\n  font-family: ui-monospace, Menlo, Consolas, monospace;\n  font-size: 12px;\n  line-height: 1.5;\n}\n.leave-copy[_ngcontent-%COMP%]   .leave-copy-repo-name[_ngcontent-%COMP%] {\n  font-size: 12px;\n  opacity: 0.75;\n}\n.leave-copy[_ngcontent-%COMP%]   .leave-copy-label[_ngcontent-%COMP%] {\n  display: block;\n  font-size: 12px;\n  font-weight: 600;\n  margin: 8px 0 2px;\n}\n.leave-copy[_ngcontent-%COMP%]   .leave-copy-message[_ngcontent-%COMP%] {\n  width: 100%;\n}\n.leave-copy[_ngcontent-%COMP%]   .leave-copy-intro[_ngcontent-%COMP%], .leave-copy[_ngcontent-%COMP%]   .leave-copy-note[_ngcontent-%COMP%] {\n  font-size: 13px;\n  opacity: 0.85;\n}\n.leave-copy[_ngcontent-%COMP%]   .leave-copy-new-branch[_ngcontent-%COMP%] {\n  margin: 4px 0 8px;\n}\n.leave-copy[_ngcontent-%COMP%]   .leave-copy-hint[_ngcontent-%COMP%] {\n  font-size: 12px;\n  opacity: 0.8;\n  margin: 4px 0 4px 28px;\n}\n\n[_nghost-%COMP%] {\n  --brg-accent: #b8860b;\n  --brg-fg: #2b2517;\n  --brg-stop: #b3261e;\n}\n\nbody.dark-theme[_nghost-%COMP%], body.dark-theme   [_nghost-%COMP%], body.milan-theme[_nghost-%COMP%], body.milan-theme   [_nghost-%COMP%] {\n  --brg-accent: #FFD700;\n  --brg-fg: #ffffff;\n  --brg-stop: #ff8a80;\n}\n\n.brigitte-head[_ngcontent-%COMP%] {\n  display: flex;\n  gap: 18px;\n  align-items: flex-start;\n  margin-bottom: 10px;\n  color: var(--brg-fg);\n}\n\n.brigitte-face[_ngcontent-%COMP%] {\n  flex: 0 0 auto;\n  width: 128px;\n  height: 128px;\n  object-fit: cover;\n  background: #000;\n  image-rendering: pixelated;\n  border: 3px solid var(--brg-accent);\n  -webkit-user-select: none;\n          user-select: none;\n}\n\n.brigitte-name[_ngcontent-%COMP%] {\n  font-family: \"Press Start 2P\", monospace;\n  font-size: 13px;\n  color: var(--brg-accent);\n  margin: 4px 0 10px;\n}\n\n.brigitte-text[_ngcontent-%COMP%] {\n  font-family: \"VT323\", monospace;\n  font-size: 22px;\n  line-height: 1.3;\n  margin: 0;\n}\n\n.launch-problems.launch-problems[_ngcontent-%COMP%] {\n  list-style: none;\n  padding: 0;\n  margin: 0 0 10px;\n  max-height: 220px;\n}\n.launch-problems.launch-problems[_ngcontent-%COMP%]   li[_ngcontent-%COMP%] {\n  display: flex;\n  gap: 8px;\n  align-items: flex-start;\n  font: inherit;\n  font-size: 14px;\n  line-height: 1.45;\n  padding: 6px 0;\n  color: var(--brg-fg);\n}\n.launch-problems.launch-problems[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  flex: 0 0 auto;\n  color: #f29900;\n}\n.launch-problems.launch-problems[_ngcontent-%COMP%]   li.stops[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  color: var(--brg-stop);\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvbWQtZXhwbG9yZXIvY29tcG9uZW50cy9sZWF2ZS1hZ2VudC1jb3B5LWRpYWxvZy9sZWF2ZS1hZ2VudC1jb3B5LWRpYWxvZy5jb21wb25lbnQuc2NzcyJdLCJuYW1lcyI6W10sIm1hcHBpbmdzIjoiQUFBQTtFQUFLLGFBQUE7RUFBZSxtQkFBQTtFQUFxQixRQUFBO0FBSXpDOztBQUhBO0VBQ0UsZ0JBQUE7RUFBa0IsZ0JBQUE7QUFPcEI7QUFORTtFQUFLLGVBQUE7RUFBaUIsZ0JBQUE7RUFBa0Isa0JBQUE7QUFXMUM7QUFWRTtFQUFLLGlCQUFBO0VBQW1CLGtCQUFBO0VBQW9CLGlCQUFBO0VBQW1CLGNBQUE7QUFnQmpFO0FBZkU7RUFBSyxxREFBQTtFQUF1RCxlQUFBO0VBQWlCLGdCQUFBO0FBb0IvRTtBQW5CRTtFQUF3QixlQUFBO0VBQWlCLGFBQUE7QUF1QjNDO0FBdEJFO0VBQW9CLGNBQUE7RUFBZ0IsZUFBQTtFQUFpQixnQkFBQTtFQUFrQixpQkFBQTtBQTRCekU7QUEzQkU7RUFBc0IsV0FBQTtBQThCeEI7QUE3QkU7RUFBc0MsZUFBQTtFQUFpQixhQUFBO0FBaUN6RDtBQWhDRTtFQUF5QixpQkFBQTtBQW1DM0I7QUFsQ0U7RUFBbUIsZUFBQTtFQUFpQixZQUFBO0VBQWMsc0JBQUE7QUF1Q3BEOztBQW5DQTtFQUFRLHFCQUFBO0VBQXVCLGlCQUFBO0VBQW1CLG1CQUFBO0FBeUNsRDs7QUF4Q0E7RUFBa0UscUJBQUE7RUFBdUIsaUJBQUE7RUFBbUIsbUJBQUE7QUE4QzVHOztBQTdDQTtFQUFpQixhQUFBO0VBQWUsU0FBQTtFQUFXLHVCQUFBO0VBQXlCLG1CQUFBO0VBQXFCLG9CQUFBO0FBcUR6Rjs7QUFwREE7RUFDRSxjQUFBO0VBQWdCLFlBQUE7RUFBYyxhQUFBO0VBQWUsaUJBQUE7RUFBbUIsZ0JBQUE7RUFBa0IsMEJBQUE7RUFDbEYsbUNBQUE7RUFBcUMseUJBQUE7VUFBQSxpQkFBQTtBQTZEdkM7O0FBM0RBO0VBQWlCLHdDQUFBO0VBQTBDLGVBQUE7RUFBaUIsd0JBQUE7RUFBMEIsa0JBQUE7QUFrRXRHOztBQWpFQTtFQUFpQiwrQkFBQTtFQUFpQyxlQUFBO0VBQWlCLGdCQUFBO0VBQWtCLFNBQUE7QUF3RXJGOztBQXZFQTtFQUNFLGdCQUFBO0VBQWtCLFVBQUE7RUFBWSxnQkFBQTtFQUFrQixpQkFBQTtBQTZFbEQ7QUE1RUU7RUFBSyxhQUFBO0VBQWUsUUFBQTtFQUFVLHVCQUFBO0VBQXlCLGFBQUE7RUFBZSxlQUFBO0VBQWlCLGlCQUFBO0VBQW1CLGNBQUE7RUFBZ0Isb0JBQUE7QUFzRjVIO0FBckZFO0VBQVcsY0FBQTtFQUFnQixjQUFBO0FBeUY3QjtBQXhGRTtFQUFvQixzQkFBQTtBQTJGdEIiLCJzb3VyY2VzQ29udGVudCI6WyJoMiB7IGRpc3BsYXk6IGZsZXg7IGFsaWduLWl0ZW1zOiBjZW50ZXI7IGdhcDogOHB4OyB9XG4ubGVhdmUtY29weSB7XG4gIG1pbi13aWR0aDogNDYwcHg7IG1heC13aWR0aDogNjQwcHg7XG4gIGgzIHsgZm9udC1zaXplOiAxM3B4OyBmb250LXdlaWdodDogNjAwOyBtYXJnaW46IDE0cHggMCA0cHg7IH1cbiAgdWwgeyBtYXJnaW46IDJweCAwIDhweDsgcGFkZGluZy1sZWZ0OiAyMHB4OyBtYXgtaGVpZ2h0OiAxNjBweDsgb3ZlcmZsb3c6IGF1dG87IH1cbiAgbGkgeyBmb250LWZhbWlseTogdWktbW9ub3NwYWNlLCBNZW5sbywgQ29uc29sYXMsIG1vbm9zcGFjZTsgZm9udC1zaXplOiAxMnB4OyBsaW5lLWhlaWdodDogMS41OyB9XG4gIC5sZWF2ZS1jb3B5LXJlcG8tbmFtZSB7IGZvbnQtc2l6ZTogMTJweDsgb3BhY2l0eTogMC43NTsgfVxuICAubGVhdmUtY29weS1sYWJlbCB7IGRpc3BsYXk6IGJsb2NrOyBmb250LXNpemU6IDEycHg7IGZvbnQtd2VpZ2h0OiA2MDA7IG1hcmdpbjogOHB4IDAgMnB4OyB9XG4gIC5sZWF2ZS1jb3B5LW1lc3NhZ2UgeyB3aWR0aDogMTAwJTsgfVxuICAubGVhdmUtY29weS1pbnRybywgLmxlYXZlLWNvcHktbm90ZSB7IGZvbnQtc2l6ZTogMTNweDsgb3BhY2l0eTogMC44NTsgfVxuICAubGVhdmUtY29weS1uZXctYnJhbmNoIHsgbWFyZ2luOiA0cHggMCA4cHg7IH1cbiAgLmxlYXZlLWNvcHktaGludCB7IGZvbnQtc2l6ZTogMTJweDsgb3BhY2l0eTogMC44OyBtYXJnaW46IDRweCAwIDRweCAyOHB4OyB9XG59XG5cbi8vIEJyaWdpdHRlOiBpbCBwYW5uZWxsbyByYWRpbyBkaSBNYXJrLCBuZWxsYSBzdWEgdmFyaWFudGUuIFN0ZXNzYSB0YXZvbG96emEgZGkgbWFyay1hc3Npc3RhbnQuY29tcG9uZW50LnNjc3MuXG46aG9zdCB7IC0tYnJnLWFjY2VudDogI2I4ODYwYjsgLS1icmctZmc6ICMyYjI1MTc7IC0tYnJnLXN0b3A6ICNiMzI2MWU7IH1cbjpob3N0LWNvbnRleHQoYm9keS5kYXJrLXRoZW1lKSwgOmhvc3QtY29udGV4dChib2R5Lm1pbGFuLXRoZW1lKSB7IC0tYnJnLWFjY2VudDogI0ZGRDcwMDsgLS1icmctZmc6ICNmZmZmZmY7IC0tYnJnLXN0b3A6ICNmZjhhODA7IH1cbi5icmlnaXR0ZS1oZWFkIHsgZGlzcGxheTogZmxleDsgZ2FwOiAxOHB4OyBhbGlnbi1pdGVtczogZmxleC1zdGFydDsgbWFyZ2luLWJvdHRvbTogMTBweDsgY29sb3I6IHZhcigtLWJyZy1mZyk7IH1cbi5icmlnaXR0ZS1mYWNlIHtcbiAgZmxleDogMCAwIGF1dG87IHdpZHRoOiAxMjhweDsgaGVpZ2h0OiAxMjhweDsgb2JqZWN0LWZpdDogY292ZXI7IGJhY2tncm91bmQ6ICMwMDA7IGltYWdlLXJlbmRlcmluZzogcGl4ZWxhdGVkO1xuICBib3JkZXI6IDNweCBzb2xpZCB2YXIoLS1icmctYWNjZW50KTsgdXNlci1zZWxlY3Q6IG5vbmU7XG59XG4uYnJpZ2l0dGUtbmFtZSB7IGZvbnQtZmFtaWx5OiAnUHJlc3MgU3RhcnQgMlAnLCBtb25vc3BhY2U7IGZvbnQtc2l6ZTogMTNweDsgY29sb3I6IHZhcigtLWJyZy1hY2NlbnQpOyBtYXJnaW46IDRweCAwIDEwcHg7IH1cbi5icmlnaXR0ZS10ZXh0IHsgZm9udC1mYW1pbHk6ICdWVDMyMycsIG1vbm9zcGFjZTsgZm9udC1zaXplOiAyMnB4OyBsaW5lLWhlaWdodDogMS4zOyBtYXJnaW46IDA7IH1cbi5sYXVuY2gtcHJvYmxlbXMubGF1bmNoLXByb2JsZW1zIHtcbiAgbGlzdC1zdHlsZTogbm9uZTsgcGFkZGluZzogMDsgbWFyZ2luOiAwIDAgMTBweDsgbWF4LWhlaWdodDogMjIwcHg7XG4gIGxpIHsgZGlzcGxheTogZmxleDsgZ2FwOiA4cHg7IGFsaWduLWl0ZW1zOiBmbGV4LXN0YXJ0OyBmb250OiBpbmhlcml0OyBmb250LXNpemU6IDE0cHg7IGxpbmUtaGVpZ2h0OiAxLjQ1OyBwYWRkaW5nOiA2cHggMDsgY29sb3I6IHZhcigtLWJyZy1mZyk7IH1cbiAgbWF0LWljb24geyBmbGV4OiAwIDAgYXV0bzsgY29sb3I6ICNmMjk5MDA7IH1cbiAgbGkuc3RvcHMgbWF0LWljb24geyBjb2xvcjogdmFyKC0tYnJnLXN0b3ApOyB9XG59XG4iXSwic291cmNlUm9vdCI6IiJ9 */"]
    });
  }
}

/***/ }),

/***/ 5562:
/*!*****************************************************************************************************!*\
  !*** ./src/app/md-explorer/components/rerun-agent-copy-dialog/rerun-agent-copy-dialog.component.ts ***!
  \*****************************************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "RerunAgentCopyDialogComponent": () => (/* binding */ RerunAgentCopyDialogComponent)
/* harmony export */ });
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_material_legacy_checkbox__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @angular/material/legacy-checkbox */ 8469);
/* harmony import */ var _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! @angular/material/legacy-form-field */ 1204);
/* harmony import */ var _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! @angular/material/legacy-input */ 2044);
/* harmony import */ var _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @angular/material/legacy-button */ 9159);
/* harmony import */ var _angular_material_icon__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! @angular/material/icon */ 7822);
/* harmony import */ var _angular_forms__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! @angular/forms */ 2508);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! @ngx-translate/core */ 8699);











function RerunAgentCopyDialogComponent_p_6_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "p", 7);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r0 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx_r0.plan.whyNot);
  }
}
const _c0 = function (a0) {
  return {
    agent: a0
  };
};
function RerunAgentCopyDialogComponent_p_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "p", 7);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](2, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r1 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind2"](2, 1, "RERUN_COPY.RUNNING", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpureFunction1"](4, _c0, ctx_r1.plan.agent)));
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_4_ng_container_10_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const ctx_r9 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" \u2014 ", ctx_r9.plan.workflow, "");
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_4_div_11_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "div", 15)(1, "span", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](4, "span", 18);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r10 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 2, "RERUN_COPY.CARD"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx_r10.plan.cardPath);
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_4_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "section")(1, "h3");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](4, "div", 15)(5, "span", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](6);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](7, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](8, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](9);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](10, RerunAgentCopyDialogComponent_ng_container_8_section_4_ng_container_10_Template, 2, 1, "ng-container", 3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](11, RerunAgentCopyDialogComponent_ng_container_8_section_4_div_11_Template, 6, 4, "div", 17);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r3 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 5, "RERUN_COPY.WHAT"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](7, 7, "RERUN_COPY.STEP"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx_r3.plan.step);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r3.plan.workflow);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r3.plan.cardPath);
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_5_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "section")(1, "h3");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](4, "div", 15)(5, "span", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](6);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](7, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](8, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](9);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](10, "date");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](11, "div", 15)(12, "span", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](13);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](14, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](15, "span", 18);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](17, "div", 15)(18, "span", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](19);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](20, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](21, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](22);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](23, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()()();
  }
  if (rf & 2) {
    const ctx_r4 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 7, "RERUN_COPY.WHAT"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](7, 9, "RERUN_COPY.LAUNCHED"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind2"](10, 11, ctx_r4.plan.launchedAt, "dd/MM/yyyy HH:mm"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](14, 14, "RERUN_COPY.CARD"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx_r4.plan.cardPath);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](20, 16, "RERUN_COPY.PROMPT"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](23, 18, ctx_r4.plan.promptFromCard ? "RERUN_COPY.PROMPT_FROM_CARD" : "RERUN_COPY.PROMPT_FROM_LAUNCH"));
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_6_div_4_ng_container_4_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const v_r12 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]().$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](v_r12.value);
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_6_div_4_ol_5_li_1_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "li");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const l_r17 = ctx.$implicit;
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](l_r17);
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_6_div_4_ol_5_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "ol");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](1, RerunAgentCopyDialogComponent_ng_container_8_section_6_div_4_ol_5_li_1_Template, 2, 1, "li", 20);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const v_r12 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]().$implicit;
    const ctx_r14 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngForOf", ctx_r14.lines(v_r12.value));
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_6_div_4_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "div", 15)(1, "span", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](3, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](4, RerunAgentCopyDialogComponent_ng_container_8_section_6_div_4_ng_container_4_Template, 2, 1, "ng-container", 3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](5, RerunAgentCopyDialogComponent_ng_container_8_section_6_div_4_ol_5_Template, 2, 1, "ol", 3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const v_r12 = ctx.$implicit;
    const ctx_r11 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](v_r12.name);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r11.lines(v_r12.value).length <= 1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r11.lines(v_r12.value).length > 1);
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_6_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "section")(1, "h3");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](4, RerunAgentCopyDialogComponent_ng_container_8_section_6_div_4_Template, 6, 3, "div", 19);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r5 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 2, ctx_r5.plan.manual ? "RERUN_COPY.VALUES_MANUAL" : "RERUN_COPY.VALUES"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngForOf", ctx_r5.plan.values);
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_7_ng_container_7_Template(rf, ctx) {
  if (rf & 1) {
    const _r22 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](1, "label", 22);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](3, "mat-form-field", 12)(4, "input", 23);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("ngModelChange", function RerunAgentCopyDialogComponent_ng_container_8_section_7_ng_container_7_Template_input_ngModelChange_4_listener($event) {
      const restoredCtx = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r22);
      const v_r20 = restoredCtx.$implicit;
      const ctx_r21 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](3);
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r21.values[v_r20.id] = $event);
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const v_r20 = ctx.$implicit;
    const ctx_r19 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵattribute"]("for", "rerunNew_" + v_r20.id);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate2"]("", v_r20.label, " (", v_r20.id, ")");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("id", "rerunNew_" + v_r20.id)("ngModel", ctx_r19.values[v_r20.id]);
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_7_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "section")(1, "h3");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](4, "p", 21);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](6, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](7, RerunAgentCopyDialogComponent_ng_container_8_section_7_ng_container_7_Template, 5, 5, "ng-container", 20);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
  }
  if (rf & 2) {
    const ctx_r6 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 3, "RERUN_COPY.NEW_VALUES"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](6, 5, ctx_r6.plan.manual ? "RERUN_COPY.NEW_VALUES_TEXT_MANUAL" : "RERUN_COPY.NEW_VALUES_TEXT"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngForOf", ctx_r6.plan.newValues);
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_details_8_Template(rf, ctx) {
  if (rf & 1) {
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "details", 24)(1, "summary");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](4, "pre");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](5);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r7 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 2, "RERUN_COPY.ASSIGNMENT"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx_r7.plan.assignment);
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_section_9_Template(rf, ctx) {
  if (rf & 1) {
    const _r24 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "section", 25)(1, "h3")(2, "mat-icon");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](3, "warning");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](5, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](6, "p");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](7);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](8, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](9, "div", 15)(10, "span", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](11);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](12, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](13, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](14);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](15, "div", 15)(16, "span", 16);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](17);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](18, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](19, "span");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](20);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](21, "mat-checkbox", 26);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("ngModelChange", function RerunAgentCopyDialogComponent_ng_container_8_section_9_Template_mat_checkbox_ngModelChange_21_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r24);
      const ctx_r23 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r23.accept = $event);
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](22);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](23, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
  }
  if (rf & 2) {
    const ctx_r8 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](5, 8, ctx_r8.plan.manual ? "RERUN_COPY.CARD_CHANGED_MANUAL" : "RERUN_COPY.CARD_CHANGED"), "");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](8, 10, "RERUN_COPY.CARD_CHANGED_TEXT"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](4);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](12, 12, ctx_r8.plan.manual ? "RERUN_COPY.TOOLS_PROJECT" : "RERUN_COPY.TOOLS_TRUSTED"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx_r8.plan.toolsTrusted.join(", ") || "\u2014");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](18, 14, "RERUN_COPY.TOOLS_NOW"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](ctx_r8.plan.toolsNow.join(", ") || "\u2014");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngModel", ctx_r8.accept);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](23, 16, "RERUN_COPY.ACCEPT"));
  }
}
function RerunAgentCopyDialogComponent_ng_container_8_Template(rf, ctx) {
  if (rf & 1) {
    const _r26 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵgetCurrentView"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerStart"](0);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](1, "p", 8);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](3, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](4, RerunAgentCopyDialogComponent_ng_container_8_section_4_Template, 12, 9, "section", 3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](5, RerunAgentCopyDialogComponent_ng_container_8_section_5_Template, 24, 20, "section", 3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](6, RerunAgentCopyDialogComponent_ng_container_8_section_6_Template, 5, 4, "section", 3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](7, RerunAgentCopyDialogComponent_ng_container_8_section_7_Template, 8, 7, "section", 3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](8, RerunAgentCopyDialogComponent_ng_container_8_details_8_Template, 6, 4, "details", 9);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](9, RerunAgentCopyDialogComponent_ng_container_8_section_9_Template, 24, 18, "section", 10);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](10, "label", 11);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](11);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](12, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](13, "mat-form-field", 12)(14, "textarea", 13);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("ngModelChange", function RerunAgentCopyDialogComponent_ng_container_8_Template_textarea_ngModelChange_14_listener($event) {
      _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵrestoreView"](_r26);
      const ctx_r25 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
      return _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵresetView"](ctx_r25.note = $event);
    });
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](15, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](16, "p", 14);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](17);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](18, "translate");
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementContainerEnd"]();
  }
  if (rf & 2) {
    const ctx_r2 = _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵnextContext"]();
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](3, 11, ctx_r2.plan.manual ? "RERUN_COPY.INTRO_MANUAL" : "RERUN_COPY.INTRO"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r2.plan.step);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r2.plan.manual);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r2.plan.values.length);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r2.plan.newValues == null ? null : ctx_r2.plan.newValues.length);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r2.plan.assignment);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx_r2.plan.cardChanged);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](12, 13, "RERUN_COPY.NOTE_LABEL"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngModel", ctx_r2.note)("placeholder", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](15, 15, "RERUN_COPY.NOTE_PLACEHOLDER"));
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
    _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](18, 17, ctx_r2.plan.nothingDelivered ? "RERUN_COPY.AFTER_NOTHING" : "RERUN_COPY.AFTER"));
  }
}
/**
 * «Riesegui l'agente»: prima di partire si vede che cosa l'agente rifarà (il passo, il giro con i suoi valori) e,
 * se la scheda ritoccata chiede strumenti diversi da quelli di cui ci si è fidati, lo si conferma. Chiude con le
 * indicazioni per l'agente, o con null (non si rilancia).
 */
class RerunAgentCopyDialogComponent {
  constructor(dialogRef, plan) {
    this.dialogRef = dialogRef;
    this.plan = plan;
    this.note = '';
    this.accept = false;
    this.values = {};
    // Mark resta aperto dopo l'ingresso nella copia, e coprirebbe «Riesegui».
    document.body.classList.add('mark-behind');
  }
  ngOnDestroy() {
    document.body.classList.remove('mark-behind');
  }
  /** Un valore con più documenti arriva uno per riga: si mostrano in elenco. */
  lines(value) {
    return (value || '').split('\n').map(v => v.trim()).filter(v => !!v);
  }
  get canStart() {
    return !this.plan.whyNot && !this.plan.running && (!this.plan.cardChanged || this.accept) && (this.plan.newValues || []).every(v => !!(this.values[v.id] || '').trim());
  }
  start() {
    if (this.canStart) this.dialogRef.close({
      note: this.note.trim(),
      acceptCardChanges: this.accept,
      values: this.values
    });
  }
  cancel() {
    this.dialogRef.close(null);
  }
  static {
    this.ɵfac = function RerunAgentCopyDialogComponent_Factory(t) {
      return new (t || RerunAgentCopyDialogComponent)(_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogRef), _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MAT_LEGACY_DIALOG_DATA));
    };
  }
  static {
    this.ɵcmp = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdefineComponent"]({
      type: RerunAgentCopyDialogComponent,
      selectors: [["app-rerun-agent-copy-dialog"]],
      decls: 18,
      vars: 16,
      consts: [["mat-dialog-title", ""], [1, "rerun-copy"], ["class", "rerun-copy-problem", 4, "ngIf"], [4, "ngIf"], ["align", "end"], ["mat-button", "", 1, "btn-rerun-cancel", 3, "click"], ["mat-flat-button", "", "color", "primary", 1, "btn-rerun-start", 3, "disabled", "click"], [1, "rerun-copy-problem"], [1, "rerun-copy-intro"], ["class", "rerun-copy-assignment", 4, "ngIf"], ["class", "rerun-copy-changed", 4, "ngIf"], ["for", "rerunCopyNote", 1, "rerun-copy-label"], ["appearance", "outline", 1, "rerun-copy-note"], ["matInput", "", "id", "rerunCopyNote", "rows", "3", 3, "ngModel", "placeholder", "ngModelChange"], [1, "rerun-copy-after"], [1, "rerun-copy-row"], [1, "rerun-copy-name"], ["class", "rerun-copy-row", 4, "ngIf"], [1, "rerun-copy-path"], ["class", "rerun-copy-row", 4, "ngFor", "ngForOf"], [4, "ngFor", "ngForOf"], [1, "rerun-copy-hint"], [1, "rerun-copy-label"], ["matInput", "", 1, "input-rerun-new-value", 3, "id", "ngModel", "ngModelChange"], [1, "rerun-copy-assignment"], [1, "rerun-copy-changed"], [1, "chk-accept-card-changes", 3, "ngModel", "ngModelChange"]],
      template: function RerunAgentCopyDialogComponent_Template(rf, ctx) {
        if (rf & 1) {
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](0, "h2", 0)(1, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](2, "replay");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](4, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](5, "mat-dialog-content", 1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](6, RerunAgentCopyDialogComponent_p_6_Template, 2, 1, "p", 2);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](7, RerunAgentCopyDialogComponent_p_7_Template, 3, 6, "p", 2);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtemplate"](8, RerunAgentCopyDialogComponent_ng_container_8_Template, 19, 19, "ng-container", 3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](9, "mat-dialog-actions", 4)(10, "button", 5);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function RerunAgentCopyDialogComponent_Template_button_click_10_listener() {
            return ctx.cancel();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](11);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](12, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](13, "button", 6);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function RerunAgentCopyDialogComponent_Template_button_click_13_listener() {
            return ctx.start();
          });
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementStart"](14, "mat-icon");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](15, "replay");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]();
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtext"](16);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipe"](17, "translate");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵelementEnd"]()();
        }
        if (rf & 2) {
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind2"](4, 7, "RERUN_COPY.TITLE", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpureFunction1"](14, _c0, ctx.plan.agent)), "\n");
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", ctx.plan.whyNot);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", !ctx.plan.whyNot && ctx.plan.running);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](1);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("ngIf", !ctx.plan.whyNot && !ctx.plan.running);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate"](_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](12, 10, "COMMON.CANCEL"));
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](2);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵproperty"]("disabled", !ctx.canStart);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵadvance"](3);
          _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵtextInterpolate1"](" ", _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵpipeBind1"](17, 12, "RERUN_COPY.START"), " ");
        }
      },
      dependencies: [_angular_common__WEBPACK_IMPORTED_MODULE_2__.NgForOf, _angular_common__WEBPACK_IMPORTED_MODULE_2__.NgIf, _angular_material_legacy_checkbox__WEBPACK_IMPORTED_MODULE_3__.MatLegacyCheckbox, _angular_material_legacy_form_field__WEBPACK_IMPORTED_MODULE_4__.MatLegacyFormField, _angular_material_legacy_input__WEBPACK_IMPORTED_MODULE_5__.MatLegacyInput, _angular_material_legacy_button__WEBPACK_IMPORTED_MODULE_6__.MatLegacyButton, _angular_material_icon__WEBPACK_IMPORTED_MODULE_7__.MatIcon, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogTitle, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogContent, _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_1__.MatLegacyDialogActions, _angular_forms__WEBPACK_IMPORTED_MODULE_8__.DefaultValueAccessor, _angular_forms__WEBPACK_IMPORTED_MODULE_8__.NgControlStatus, _angular_forms__WEBPACK_IMPORTED_MODULE_8__.NgModel, _angular_common__WEBPACK_IMPORTED_MODULE_2__.DatePipe, _ngx_translate_core__WEBPACK_IMPORTED_MODULE_9__.TranslatePipe],
      styles: [".rerun-copy[_ngcontent-%COMP%] {\n  min-width: 520px;\n  max-width: 720px;\n}\n.rerun-copy[_ngcontent-%COMP%]   h3[_ngcontent-%COMP%] {\n  margin: 16px 0 6px;\n  font-size: 13px;\n  font-weight: 600;\n  display: flex;\n  align-items: center;\n  gap: 6px;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-row[_ngcontent-%COMP%] {\n  display: grid;\n  grid-template-columns: 180px 1fr;\n  gap: 12px;\n  padding: 3px 0;\n  font-size: 13px;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-row[_ngcontent-%COMP%]   ol[_ngcontent-%COMP%] {\n  margin: 0;\n  padding-left: 18px;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-name[_ngcontent-%COMP%] {\n  opacity: 0.7;\n  word-break: break-word;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-path[_ngcontent-%COMP%] {\n  font-family: monospace;\n  font-size: 12px;\n  word-break: break-all;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-problem[_ngcontent-%COMP%] {\n  padding: 10px 12px;\n  border-left: 3px solid #c62828;\n  background: rgba(198, 40, 40, 0.08);\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-changed[_ngcontent-%COMP%] {\n  margin-top: 12px;\n  padding: 4px 12px 10px;\n  border-left: 3px solid #ef6c00;\n  background: rgba(239, 108, 0, 0.08);\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-changed[_ngcontent-%COMP%]   mat-icon[_ngcontent-%COMP%] {\n  font-size: 18px;\n  width: 18px;\n  height: 18px;\n  color: #ef6c00;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-changed[_ngcontent-%COMP%]   p[_ngcontent-%COMP%] {\n  margin: 0 0 6px;\n  font-size: 13px;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-label[_ngcontent-%COMP%] {\n  display: block;\n  margin: 16px 0 4px;\n  font-size: 13px;\n  font-weight: 600;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-note[_ngcontent-%COMP%] {\n  width: 100%;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-hint[_ngcontent-%COMP%] {\n  font-size: 12px;\n  opacity: 0.75;\n  margin: 0 0 4px;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-assignment[_ngcontent-%COMP%] {\n  margin-top: 14px;\n  font-size: 13px;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-assignment[_ngcontent-%COMP%]   summary[_ngcontent-%COMP%] {\n  cursor: pointer;\n  font-weight: 600;\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-assignment[_ngcontent-%COMP%]   pre[_ngcontent-%COMP%] {\n  white-space: pre-wrap;\n  word-break: break-word;\n  max-height: 260px;\n  overflow: auto;\n  margin: 6px 0 0;\n  padding: 8px 10px;\n  font-size: 12px;\n  border-radius: 4px;\n  background: rgba(127, 127, 127, 0.1);\n}\n.rerun-copy[_ngcontent-%COMP%]   .rerun-copy-after[_ngcontent-%COMP%] {\n  font-size: 12px;\n  opacity: 0.75;\n  margin: 0;\n}\n/*# sourceMappingURL=data:application/json;charset=utf-8;base64,eyJ2ZXJzaW9uIjozLCJzb3VyY2VzIjpbIndlYnBhY2s6Ly8uL3NyYy9hcHAvbWQtZXhwbG9yZXIvY29tcG9uZW50cy9yZXJ1bi1hZ2VudC1jb3B5LWRpYWxvZy9yZXJ1bi1hZ2VudC1jb3B5LWRpYWxvZy5jb21wb25lbnQuc2NzcyJdLCJuYW1lcyI6W10sIm1hcHBpbmdzIjoiQUFBQTtFQUNFLGdCQUFBO0VBQ0EsZ0JBQUE7QUFDRjtBQUNFO0VBQ0Usa0JBQUE7RUFDQSxlQUFBO0VBQ0EsZ0JBQUE7RUFDQSxhQUFBO0VBQ0EsbUJBQUE7RUFDQSxRQUFBO0FBQ0o7QUFFRTtFQUNFLGFBQUE7RUFDQSxnQ0FBQTtFQUNBLFNBQUE7RUFDQSxjQUFBO0VBQ0EsZUFBQTtBQUFKO0FBRUk7RUFBSyxTQUFBO0VBQVcsa0JBQUE7QUFFcEI7QUFDRTtFQUFtQixZQUFBO0VBQWMsc0JBQUE7QUFHbkM7QUFGRTtFQUFtQixzQkFBQTtFQUF3QixlQUFBO0VBQWlCLHFCQUFBO0FBTzlEO0FBTEU7RUFDRSxrQkFBQTtFQUNBLDhCQUFBO0VBQ0EsbUNBQUE7QUFPSjtBQUpFO0VBQ0UsZ0JBQUE7RUFDQSxzQkFBQTtFQUNBLDhCQUFBO0VBQ0EsbUNBQUE7QUFNSjtBQUpJO0VBQVcsZUFBQTtFQUFpQixXQUFBO0VBQWEsWUFBQTtFQUFjLGNBQUE7QUFVM0Q7QUFUSTtFQUFJLGVBQUE7RUFBaUIsZUFBQTtBQWF6QjtBQVZFO0VBQW9CLGNBQUE7RUFBZ0Isa0JBQUE7RUFBb0IsZUFBQTtFQUFpQixnQkFBQTtBQWdCM0U7QUFmRTtFQUFtQixXQUFBO0FBa0JyQjtBQWpCRTtFQUFtQixlQUFBO0VBQWlCLGFBQUE7RUFBZSxlQUFBO0FBc0JyRDtBQXJCRTtFQUNFLGdCQUFBO0VBQ0EsZUFBQTtBQXVCSjtBQXRCSTtFQUFVLGVBQUE7RUFBaUIsZ0JBQUE7QUEwQi9CO0FBekJJO0VBQ0UscUJBQUE7RUFDQSxzQkFBQTtFQUNBLGlCQUFBO0VBQ0EsY0FBQTtFQUNBLGVBQUE7RUFDQSxpQkFBQTtFQUNBLGVBQUE7RUFDQSxrQkFBQTtFQUNBLG9DQUFBO0FBMkJOO0FBeEJFO0VBQW9CLGVBQUE7RUFBaUIsYUFBQTtFQUFlLFNBQUE7QUE2QnREIiwic291cmNlc0NvbnRlbnQiOlsiLnJlcnVuLWNvcHkge1xuICBtaW4td2lkdGg6IDUyMHB4O1xuICBtYXgtd2lkdGg6IDcyMHB4O1xuXG4gIGgzIHtcbiAgICBtYXJnaW46IDE2cHggMCA2cHg7XG4gICAgZm9udC1zaXplOiAxM3B4O1xuICAgIGZvbnQtd2VpZ2h0OiA2MDA7XG4gICAgZGlzcGxheTogZmxleDtcbiAgICBhbGlnbi1pdGVtczogY2VudGVyO1xuICAgIGdhcDogNnB4O1xuICB9XG5cbiAgLnJlcnVuLWNvcHktcm93IHtcbiAgICBkaXNwbGF5OiBncmlkO1xuICAgIGdyaWQtdGVtcGxhdGUtY29sdW1uczogMTgwcHggMWZyO1xuICAgIGdhcDogMTJweDtcbiAgICBwYWRkaW5nOiAzcHggMDtcbiAgICBmb250LXNpemU6IDEzcHg7XG5cbiAgICBvbCB7IG1hcmdpbjogMDsgcGFkZGluZy1sZWZ0OiAxOHB4OyB9XG4gIH1cblxuICAucmVydW4tY29weS1uYW1lIHsgb3BhY2l0eTogMC43OyB3b3JkLWJyZWFrOiBicmVhay13b3JkOyB9XG4gIC5yZXJ1bi1jb3B5LXBhdGggeyBmb250LWZhbWlseTogbW9ub3NwYWNlOyBmb250LXNpemU6IDEycHg7IHdvcmQtYnJlYWs6IGJyZWFrLWFsbDsgfVxuXG4gIC5yZXJ1bi1jb3B5LXByb2JsZW0ge1xuICAgIHBhZGRpbmc6IDEwcHggMTJweDtcbiAgICBib3JkZXItbGVmdDogM3B4IHNvbGlkICNjNjI4Mjg7XG4gICAgYmFja2dyb3VuZDogcmdiYSgxOTgsIDQwLCA0MCwgMC4wOCk7XG4gIH1cblxuICAucmVydW4tY29weS1jaGFuZ2VkIHtcbiAgICBtYXJnaW4tdG9wOiAxMnB4O1xuICAgIHBhZGRpbmc6IDRweCAxMnB4IDEwcHg7XG4gICAgYm9yZGVyLWxlZnQ6IDNweCBzb2xpZCAjZWY2YzAwO1xuICAgIGJhY2tncm91bmQ6IHJnYmEoMjM5LCAxMDgsIDAsIDAuMDgpO1xuXG4gICAgbWF0LWljb24geyBmb250LXNpemU6IDE4cHg7IHdpZHRoOiAxOHB4OyBoZWlnaHQ6IDE4cHg7IGNvbG9yOiAjZWY2YzAwOyB9XG4gICAgcCB7IG1hcmdpbjogMCAwIDZweDsgZm9udC1zaXplOiAxM3B4OyB9XG4gIH1cblxuICAucmVydW4tY29weS1sYWJlbCB7IGRpc3BsYXk6IGJsb2NrOyBtYXJnaW46IDE2cHggMCA0cHg7IGZvbnQtc2l6ZTogMTNweDsgZm9udC13ZWlnaHQ6IDYwMDsgfVxuICAucmVydW4tY29weS1ub3RlIHsgd2lkdGg6IDEwMCU7IH1cbiAgLnJlcnVuLWNvcHktaGludCB7IGZvbnQtc2l6ZTogMTJweDsgb3BhY2l0eTogMC43NTsgbWFyZ2luOiAwIDAgNHB4OyB9XG4gIC5yZXJ1bi1jb3B5LWFzc2lnbm1lbnQge1xuICAgIG1hcmdpbi10b3A6IDE0cHg7XG4gICAgZm9udC1zaXplOiAxM3B4O1xuICAgIHN1bW1hcnkgeyBjdXJzb3I6IHBvaW50ZXI7IGZvbnQtd2VpZ2h0OiA2MDA7IH1cbiAgICBwcmUge1xuICAgICAgd2hpdGUtc3BhY2U6IHByZS13cmFwO1xuICAgICAgd29yZC1icmVhazogYnJlYWstd29yZDtcbiAgICAgIG1heC1oZWlnaHQ6IDI2MHB4O1xuICAgICAgb3ZlcmZsb3c6IGF1dG87XG4gICAgICBtYXJnaW46IDZweCAwIDA7XG4gICAgICBwYWRkaW5nOiA4cHggMTBweDtcbiAgICAgIGZvbnQtc2l6ZTogMTJweDtcbiAgICAgIGJvcmRlci1yYWRpdXM6IDRweDtcbiAgICAgIGJhY2tncm91bmQ6IHJnYmEoMTI3LCAxMjcsIDEyNywgMC4xKTtcbiAgICB9XG4gIH1cbiAgLnJlcnVuLWNvcHktYWZ0ZXIgeyBmb250LXNpemU6IDEycHg7IG9wYWNpdHk6IDAuNzU7IG1hcmdpbjogMDsgfVxufVxuIl0sInNvdXJjZVJvb3QiOiIifQ== */"]
    });
  }
}

/***/ }),

/***/ 278:
/*!******************************************************************!*\
  !*** ./src/app/md-explorer/services/agent-city-state.service.ts ***!
  \******************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "AgentCityStateService": () => (/* binding */ AgentCityStateService)
/* harmony export */ });
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! rxjs */ 6317);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _projects_services_project_settings_service__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ../../projects/services/project-settings.service */ 5450);



/**
 * Stato del master switch "città degli agenti" (`agentCity.enabled` in
 * .development.yml) per il progetto aperto.
 *
 * Vive in un service condiviso perché i due punti che lo usano sono lontani fra
 * loro: la toolbar, che mostra o nasconde i comandi della città, e le impostazioni
 * di progetto, che lo cambiano. Senza un canale comune la toolbar resterebbe ferma
 * allo stato letto all'apertura del progetto.
 */
class AgentCityStateService {
  constructor(projectSettings) {
    this.projectSettings = projectSettings;
    this.enabledSubject = new rxjs__WEBPACK_IMPORTED_MODULE_1__.BehaviorSubject(false);
    /** Progetto a cui si riferisce lo stato pubblicato: quello aperto nella toolbar. */
    this.currentPath = '';
    /** true solo quando il progetto aperto ha la città attiva. */
    this.enabled$ = this.enabledSubject.asObservable();
  }
  /** Rilegge il flag dal backend. Nessun progetto aperto → città spenta, senza chiamata. */
  refresh(projectPath) {
    this.currentPath = projectPath || '';
    if (!this.currentPath) {
      this.enabledSubject.next(false);
      return;
    }
    const asked = this.currentPath;
    this.projectSettings.getAgentCity(asked).subscribe({
      next: cfg => {
        if (asked === this.currentPath) this.enabledSubject.next(!!cfg?.enabled);
      },
      error: err => {
        // Stato ignoto: nascondiamo i comandi della città e lo dichiariamo, invece
        // di mostrarli come se il flag fosse acceso.
        console.warn('[AgentCity] stato non leggibile, comandi della città nascosti:', err);
        if (asked === this.currentPath) this.enabledSubject.next(false);
      }
    });
  }
  /**
   * Allinea lo stato alla risposta di un salvataggio, senza una rilettura.
   * Il path è obbligatorio: le impostazioni si aprono anche su un progetto della
   * lista diverso da quello aperto, e il suo flag non deve toccare la toolbar.
   */
  set(projectPath, enabled) {
    if (!projectPath || projectPath !== this.currentPath) return;
    this.enabledSubject.next(!!enabled);
  }
  static {
    this.ɵfac = function AgentCityStateService_Factory(t) {
      return new (t || AgentCityStateService)(_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵinject"](_projects_services_project_settings_service__WEBPACK_IMPORTED_MODULE_0__.ProjectSettingsService));
    };
  }
  static {
    this.ɵprov = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdefineInjectable"]({
      token: AgentCityStateService,
      factory: AgentCityStateService.ɵfac,
      providedIn: 'root'
    });
  }
}

/***/ }),

/***/ 242:
/*!*****************************************************************!*\
  !*** ./src/app/md-explorer/services/agent-workspace.service.ts ***!
  \*****************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "AgentWorkspaceService": () => (/* binding */ AgentWorkspaceService)
/* harmony export */ });
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_7__ = __webpack_require__(/*! rxjs */ 6317);
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_8__ = __webpack_require__(/*! rxjs */ 228);
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_9__ = __webpack_require__(/*! rxjs */ 745);
/* harmony import */ var _components_leave_agent_copy_dialog_leave_agent_copy_dialog_component__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ../components/leave-agent-copy-dialog/leave-agent-copy-dialog.component */ 5215);
/* harmony import */ var _components_rerun_agent_copy_dialog_rerun_agent_copy_dialog_component__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! ../components/rerun-agent-copy-dialog/rerun-agent-copy-dialog.component */ 5562);
/* harmony import */ var rxjs_operators__WEBPACK_IMPORTED_MODULE_10__ = __webpack_require__(/*! rxjs/operators */ 2673);
/* harmony import */ var rxjs_operators__WEBPACK_IMPORTED_MODULE_11__ = __webpack_require__(/*! rxjs/operators */ 635);
/* harmony import */ var rxjs_operators__WEBPACK_IMPORTED_MODULE_12__ = __webpack_require__(/*! rxjs/operators */ 9337);
/* harmony import */ var rxjs_operators__WEBPACK_IMPORTED_MODULE_13__ = __webpack_require__(/*! rxjs/operators */ 2313);
/* harmony import */ var _models_md_file__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! ../models/md-file */ 1115);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_14__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _angular_common_http__WEBPACK_IMPORTED_MODULE_15__ = __webpack_require__(/*! @angular/common/http */ 8987);
/* harmony import */ var _projects_service__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! ./projects.service */ 9753);
/* harmony import */ var _signalR_services_server_messages_service__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! ../../signalR/services/server-messages.service */ 8635);
/* harmony import */ var _md_file_service__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! ./md-file.service */ 4169);
/* harmony import */ var _review_context_service__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! ./review-context.service */ 2344);
/* harmony import */ var _angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_16__ = __webpack_require__(/*! @angular/material/legacy-dialog */ 8446);
/* harmony import */ var _angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_17__ = __webpack_require__(/*! @angular/material/legacy-snack-bar */ 7402);
/* harmony import */ var _ngx_translate_core__WEBPACK_IMPORTED_MODULE_18__ = __webpack_require__(/*! @ngx-translate/core */ 8699);














/**
 * Lavorare nella copia di un agente «come dopo un cambio di ramo».
 *
 * Entrando, il servizio ripunta QUESTA finestra sulla scrivania dell'agente: l'albero, l'indice, la ricerca e
 * i documenti sono i suoi, e si possono modificare. Il progetto resta lo stesso per tutto ciò che è della
 * città (posta, registro, differenze). Uscendo si torna alla propria cartella; se nella copia c'è lavoro da
 * salvare, la persona autorizza commit e pubblicazione in un gesto solo, oppure resta.
 */
class AgentWorkspaceService {
  constructor(http, projects, messages, mdFiles, review, dialog, snackBar, translate) {
    this.http = http;
    this.projects = projects;
    this.messages = messages;
    this.mdFiles = mdFiles;
    this.review = review;
    this.dialog = dialog;
    this.snackBar = snackBar;
    this.translate = translate;
    /** L'agente nella cui copia lavora questa finestra (null = il proprio progetto). */
    this.inside$ = new rxjs__WEBPACK_IMPORTED_MODULE_7__.BehaviorSubject(null);
    /**
     * Cosa sta succedendo adesso: entrare e uscire durano qualche secondo (controlli, pubblicazione, albero da
     * ricaricare), e in quel tempo chi ha premuto deve vederlo. Serve anche da guardia: un secondo clic mentre
     * il primo lavora non fa partire niente.
     */
    this.busy$ = new rxjs__WEBPACK_IMPORTED_MODULE_7__.BehaviorSubject(null);
    /** D20: il giro nella cui copia lavora questa finestra (null = nessuno). */
    this.insideRound$ = new rxjs__WEBPACK_IMPORTED_MODULE_7__.BehaviorSubject(null);
    /**
     * La cartella della copia in cui lavora questa finestra, dell'agente o del giro (null = il proprio progetto). È la
     * cartella di git della finestra: la barra in alto legge ramo, file in attesa e pubblicazione da qui, così dentro una
     * copia non racconta (e non salva) il ramo della cartella del progetto.
     */
    this.copyPath$ = new rxjs__WEBPACK_IMPORTED_MODULE_7__.BehaviorSubject(null);
    /** L'agente che sta rilavorando in questa copia (null = nessuno). */
    this.rerunning$ = new rxjs__WEBPACK_IMPORTED_MODULE_7__.BehaviorSubject(null);
    /** Il rilancio è finito: com'è andata (error null = bene). */
    this.rerunEnded$ = new rxjs__WEBPACK_IMPORTED_MODULE_8__.Subject();
    /** Il ramo git della copia in cui si lavora (la striscia lo dice). */
    this.insideBranch = null;
    this.roundPath = null;
    this.messages.agentCopyRerun$.subscribe(e => {
      if (e.agentName !== this.inside && e.agentName !== this.rerunning$.value) return;
      this.rerunning$.next(e.phase === 'started' ? e.agentName : null);
      if (e.phase !== 'started') {
        this.rerunEnded$.next({
          agent: e.agentName,
          error: e.error || null,
          files: e.files || 0
        });
        // Il lavoro rifatto è nella copia: albero e differenze da capo.
        if (this.inside) this.mdFiles.loadAll(null, null);
      }
    });
  }
  /**
   * «Riesegui l'agente»: mostra che cosa l'agente rifarà (passo, giro, valori) e lo fa partire nella copia, con la
   * scheda della copia. Emette true se è partito, false se la persona ha lasciato stare.
   */
  rerun() {
    const agentName = this.inside;
    if (!agentName || this.busy$.value || this.rerunning$.value) return (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(false);
    return this.http.post('../api/AgentWorkspace/rerun-plan', this.body(agentName)).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_10__.switchMap)(plan => this.dialog.open(_components_rerun_agent_copy_dialog_rerun_agent_copy_dialog_component__WEBPACK_IMPORTED_MODULE_1__.RerunAgentCopyDialogComponent, {
      data: plan,
      autoFocus: false
    }).afterClosed()), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_10__.switchMap)(answer => {
      if (!answer) return (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(false);
      this.rerunning$.next(agentName);
      return this.http.post('../api/AgentWorkspace/rerun', {
        ...this.body(agentName),
        ...answer
      }).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_11__.map)(() => true), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_12__.tap)({
        error: () => this.rerunning$.next(null)
      }));
    }));
  }
  get inside() {
    return this.inside$.value;
  }
  body(agentName) {
    return {
      projectPath: this.projects.currentProjects$.value?.path || '',
      agentName,
      connectionId: this.messages.connectionId
    };
  }
  /** Un lancio finito senza consegnare file: la sua copia torna su un posto di lavoro, poi ci si entra. */
  takeLaunch(run) {
    return this.http.post('../api/AgentWorkspace/take-launch', {
      projectPath: this.body('').projectPath,
      run
    }).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_10__.switchMap)(taken => this.enter(taken.agent).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_11__.map)(entered => entered ? taken : null))));
  }
  enter(agentName) {
    if (this.busy$.value) return (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(null);
    // Dalla copia di un giro si passa alla copia dell'agente passando dal progetto: la copia del giro resta com'è.
    const fromRound = this.insideRound$.value ? this.http.post('../api/AgentWorkspace/round-leave', this.body('')).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_12__.tap)(() => this.insideRound$.next(null))) : (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(null);
    this.busy$.next({
      what: 'entering',
      agent: agentName
    });
    return fromRound.pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_10__.switchMap)(() => this.http.post('../api/AgentWorkspace/enter', this.body(agentName))), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_12__.tap)(r => {
      this.insideBranch = r?.branch || null;
      this.inside$.next(agentName);
      this.copyPath$.next(r?.worktreePath || null);
      this.review.enterAgent(agentName);
      this.reloadEverything();
    }), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_13__.finalize)(() => this.busy$.next(null)));
  }
  /**
   * Torna al proprio lavoro. Fuori da una copia è solo l'uscita dalla revisione. Dentro una copia, se c'è
   * lavoro da salvare si apre la finestra di uscita: la persona vede cosa verrà committato e pubblicato e lo
   * autorizza, oppure resta. Emette ciò che è stato pubblicato; `null` = è rimasta nella copia.
   */
  leave(discard = false) {
    const agentName = this.inside;
    if (!agentName) {
      this.review.backToUser();
      return (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)([]);
    }
    if (this.busy$.value) return (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(null);
    this.busy$.next({
      what: 'leaving',
      agent: agentName
    });
    // «Annulla»: niente da salvare né da pubblicare, il lavoro torna in coda all'agente e la finestra al progetto.
    if (discard) return this.postLeave(agentName, false, null, true).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_13__.finalize)(() => this.busy$.next(null)));
    return this.http.post('../api/AgentWorkspace/pending', this.body(agentName)).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_10__.switchMap)(pending => {
      if (!pending.uncommitted.length && !pending.unpublished.length) return this.postLeave(agentName, false, null);
      return this.dialog.open(_components_leave_agent_copy_dialog_leave_agent_copy_dialog_component__WEBPACK_IMPORTED_MODULE_0__.LeaveAgentCopyDialogComponent, {
        data: {
          agent: agentName,
          pending
        },
        autoFocus: false
      }).afterClosed().pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_10__.switchMap)(message => {
        if (message === null || message === undefined) return (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(null);
        this.busy$.next({
          what: 'saving',
          agent: agentName
        });
        return this.postLeave(agentName, true, message);
      }));
    }), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_13__.finalize)(() => this.busy$.next(null)));
  }
  postLeave(agentName, authorized, commitMessage, discard = false) {
    return this.http.post('../api/AgentWorkspace/leave', {
      ...this.body(agentName),
      authorized,
      commitMessage,
      discard
    }).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_12__.tap)(r => {
      if (r?.notice) this.snackBar.open(r.notice, 'OK', {
        duration: 12000
      });
    }), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_11__.map)(r => r?.notice ? null : r?.published || []), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_12__.tap)(() => {
      this.insideBranch = null;
      this.inside$.next(null);
      this.copyPath$.next(null);
      this.review.backToUser();
      this.reloadEverything();
    }));
  }
  /** La finestra è stata ricaricata mentre si era dentro una copia: lo stato sta nel servizio, e si riprende. */
  resume() {
    const projectPath = this.projects.currentProjects$.value?.path;
    if (!projectPath || this.inside || this.insideRound$.value) return;
    this.http.get('../api/AgentWorkspace/current', {
      params: {
        projectPath
      }
    }).subscribe({
      next: r => {
        if (r?.agent && !this.inside) this.enter(r.agent).subscribe({
          error: () => {}
        });else if (r?.round && !this.insideRound$.value) this.enterRound(r.round.roundId, false).subscribe({
          error: () => {}
        });
      },
      error: () => {}
    });
  }
  /**
   * D20: entra nella copia del giro (la crea, se su questo computer non c'è): albero, documenti e MarkAgent lavorano lì.
   * Un avviso lo dice, oltre alla striscia. Da dentro la copia di un agente se ne esce prima, con il suo salvataggio.
   */
  enterRound(roundId, notice = true) {
    if (this.busy$.value) return (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(null);
    if (this.inside) {
      return this.leave().pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_10__.switchMap)(left => left === null ? (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(null) : this.enterRound(roundId, notice)));
    }
    this.busy$.next({
      what: 'roundEntering',
      agent: roundId
    });
    return this.http.post('../api/AgentWorkspace/round-enter', {
      ...this.body(''),
      roundId
    }).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_12__.tap)(r => this.roundPath = r.path || null), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_11__.map)(r => ({
      roundId: r.roundId,
      title: r.title,
      branch: r.branch
    })), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_12__.tap)(r => {
      this.insideRound$.next(r);
      this.copyPath$.next(this.roundPath);
      this.reloadEverything();
      if (notice) this.snackBar.open(this.translate.instant('MAIN_CONTENT.ROUND_ENTERED', {
        title: r.title,
        branch: r.branch
      }), this.translate.instant('COMMON.CLOSE'), {
        duration: 12000
      });
    }), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_13__.finalize)(() => this.busy$.next(null)));
  }
  /** D20: torna al progetto dalla copia del giro. La copia resta com'è, con il lavoro non salvato. */
  leaveRound() {
    const round = this.insideRound$.value;
    if (!round) return (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(true);
    if (this.busy$.value) return (0,rxjs__WEBPACK_IMPORTED_MODULE_9__.of)(false);
    this.busy$.next({
      what: 'roundLeaving',
      agent: round.title
    });
    return this.http.post('../api/AgentWorkspace/round-leave', this.body('')).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_11__.map)(() => true), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_12__.tap)(() => {
      this.insideRound$.next(null);
      this.copyPath$.next(null);
      this.reloadEverything();
    }), (0,rxjs_operators__WEBPACK_IMPORTED_MODULE_13__.finalize)(() => this.busy$.next(null)));
  }
  /** D20: che cosa, dove la persona scrive per il giro, non è salvato né pubblicato. */
  roundPending(roundId) {
    return this.http.post('../api/AgentWorkspace/round-pending', {
      ...this.body(''),
      roundId
    });
  }
  /** D20: commit e pubblicazione nel ramo del giro, autorizzati dalla persona. */
  roundSave(roundId, commitMessage) {
    return this.http.post('../api/AgentWorkspace/round-save', {
      ...this.body(''),
      roundId,
      commitMessage
    });
  }
  /** La cartella di lavoro è cambiata: via il documento aperto (era dell'altra cartella), albero da capo. */
  reloadEverything() {
    const welcome = new _models_md_file__WEBPACK_IMPORTED_MODULE_2__.MdFile('Welcome to MDExplorer', '/../welcome.html', 0, false);
    welcome.relativePath = '/../../welcome.html';
    this.mdFiles.setSelectedMdFileFromSideNav(welcome);
    this.mdFiles.loadAll(null, null);
  }
  static {
    this.ɵfac = function AgentWorkspaceService_Factory(t) {
      return new (t || AgentWorkspaceService)(_angular_core__WEBPACK_IMPORTED_MODULE_14__["ɵɵinject"](_angular_common_http__WEBPACK_IMPORTED_MODULE_15__.HttpClient), _angular_core__WEBPACK_IMPORTED_MODULE_14__["ɵɵinject"](_projects_service__WEBPACK_IMPORTED_MODULE_3__.ProjectsService), _angular_core__WEBPACK_IMPORTED_MODULE_14__["ɵɵinject"](_signalR_services_server_messages_service__WEBPACK_IMPORTED_MODULE_4__.MdServerMessagesService), _angular_core__WEBPACK_IMPORTED_MODULE_14__["ɵɵinject"](_md_file_service__WEBPACK_IMPORTED_MODULE_5__.MdFileService), _angular_core__WEBPACK_IMPORTED_MODULE_14__["ɵɵinject"](_review_context_service__WEBPACK_IMPORTED_MODULE_6__.ReviewContextService), _angular_core__WEBPACK_IMPORTED_MODULE_14__["ɵɵinject"](_angular_material_legacy_dialog__WEBPACK_IMPORTED_MODULE_16__.MatLegacyDialog), _angular_core__WEBPACK_IMPORTED_MODULE_14__["ɵɵinject"](_angular_material_legacy_snack_bar__WEBPACK_IMPORTED_MODULE_17__.MatLegacySnackBar), _angular_core__WEBPACK_IMPORTED_MODULE_14__["ɵɵinject"](_ngx_translate_core__WEBPACK_IMPORTED_MODULE_18__.TranslateService));
    };
  }
  static {
    this.ɵprov = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_14__["ɵɵdefineInjectable"]({
      token: AgentWorkspaceService,
      factory: AgentWorkspaceService.ɵfac,
      providedIn: 'root'
    });
  }
}

/***/ }),

/***/ 9595:
/*!***************************************************************!*\
  !*** ./src/app/md-explorer/services/external-apps.service.ts ***!
  \***************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "ExternalAppsService": () => (/* binding */ ExternalAppsService)
/* harmony export */ });
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _angular_common_http__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @angular/common/http */ 8987);
/* harmony import */ var _signalR_services_server_messages_service__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ../../signalR/services/server-messages.service */ 8635);



class ExternalAppsService {
  constructor(http, serverMessages) {
    this.http = http;
    this.serverMessages = serverMessages;
  }
  get connectionId() {
    return this.serverMessages.connectionId || '';
  }
  getApps() {
    return this.http.get(`/api/MdExternalApps?ConnectionId=${this.connectionId}`);
  }
  addApp(app, projectPath) {
    const params = {};
    if (projectPath) params.projectPath = projectPath;
    return this.http.post(`/api/MdExternalApps/Add`, app, {
      params
    });
  }
  deleteApp(id, projectPath) {
    const params = {};
    if (projectPath) params.projectPath = projectPath;
    return this.http.delete(`/api/MdExternalApps/${encodeURIComponent(id)}`, {
      params
    });
  }
  getConfig(projectPath) {
    const params = {};
    if (projectPath) params.projectPath = projectPath;
    return this.http.get(`/api/MdExternalApps/config`, {
      params
    });
  }
  saveTree(tree, projectPath) {
    const params = {};
    if (projectPath) params.projectPath = projectPath;
    return this.http.put(`/api/MdExternalApps/tree`, tree, {
      params
    });
  }
  saveConfig(config, projectPath) {
    const params = {};
    if (projectPath) params.projectPath = projectPath;
    return this.http.put(`/api/MdExternalApps/config`, config, {
      params
    });
  }
  static {
    this.ɵfac = function ExternalAppsService_Factory(t) {
      return new (t || ExternalAppsService)(_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵinject"](_angular_common_http__WEBPACK_IMPORTED_MODULE_2__.HttpClient), _angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵinject"](_signalR_services_server_messages_service__WEBPACK_IMPORTED_MODULE_0__.MdServerMessagesService));
    };
  }
  static {
    this.ɵprov = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_1__["ɵɵdefineInjectable"]({
      token: ExternalAppsService,
      factory: ExternalAppsService.ɵfac,
      providedIn: 'root'
    });
  }
}

/***/ }),

/***/ 2344:
/*!****************************************************************!*\
  !*** ./src/app/md-explorer/services/review-context.service.ts ***!
  \****************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "ReviewContextService": () => (/* binding */ ReviewContextService)
/* harmony export */ });
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! rxjs */ 6317);
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! rxjs */ 228);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @angular/core */ 2560);


/**
 * Di chi è il lavoro che stai guardando adesso.
 *
 * `null` = il tuo. Il nome di un agente = sei entrato in revisione sul suo posto di lavoro,
 * e da quel momento il tab delle differenze, gli aggregati e il commit parlano di lui.
 *
 * Vive in un servizio e non dentro un componente perché il contesto è la stessa cosa per
 * superfici diverse — il tab, la finestrella del commit, l'intestazione — e due copie dello
 * stesso stato prima o poi si contraddicono.
 */
class ReviewContextService {
  constructor() {
    this.agent$ = new rxjs__WEBPACK_IMPORTED_MODULE_0__.BehaviorSubject(null);
    /**
     * Qualcuno chiede di far vedere le differenze. Passa di qui perché chi lo chiede — la
     * finestrella del commit, in un altro angolo dell'applicazione — non deve sapere in che
     * posizione sta quel tab: lo sa solo chi i tab li dichiara.
     */
    this.showChanges$ = new rxjs__WEBPACK_IMPORTED_MODULE_1__.Subject();
  }
  showChanges() {
    this.showChanges$.next();
  }
  get agent() {
    return this.agent$.value;
  }
  enterAgent(agentName) {
    this.agent$.next(agentName);
  }
  backToUser() {
    this.agent$.next(null);
  }
  static {
    this.ɵfac = function ReviewContextService_Factory(t) {
      return new (t || ReviewContextService)();
    };
  }
  static {
    this.ɵprov = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_2__["ɵɵdefineInjectable"]({
      token: ReviewContextService,
      factory: ReviewContextService.ɵfac,
      providedIn: 'root'
    });
  }
}

/***/ }),

/***/ 5450:
/*!***************************************************************!*\
  !*** ./src/app/projects/services/project-settings.service.ts ***!
  \***************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "ProjectSettingsService": () => (/* binding */ ProjectSettingsService)
/* harmony export */ });
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! rxjs */ 228);
/* harmony import */ var rxjs_operators__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! rxjs/operators */ 9337);
/* harmony import */ var _environments_version__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ../../../environments/version */ 9279);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _angular_common_http__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! @angular/common/http */ 8987);





class ProjectSettingsService {
  constructor(http) {
    this.http = http;
    /** Chi mostra la fascia delle etichette sopra il documento la ricarica quando l'impostazione cambia. */
    this.documentLabelsChanged$ = new rxjs__WEBPACK_IMPORTED_MODULE_1__.Subject();
    /** Chi mostra qualcosa solo con OKF acceso (il pulsante degli attributi nella barra) lo ricarica quando la scelta cambia. */
    this.okfChanged$ = new rxjs__WEBPACK_IMPORTED_MODULE_1__.Subject();
  }
  getProjectSettings() {
    const url = '../api/ProjectSettings/GetProjectSettings';
    return this.http.get(url);
  }
  saveProjectSetting(setting) {
    const url = '../api/ProjectSettings/SaveProjectSetting';
    return this.http.post(url, setting);
  }
  getRule1Setting() {
    const url = '../api/ProjectSettings/GetRule1Setting';
    return this.http.get(url);
  }
  setRule1Setting(enabled) {
    const url = '../api/ProjectSettings/SetRule1Setting';
    return this.http.post(url, {
      enabled
    });
  }
  getDocumentLabelsSetting() {
    return this.http.get('../api/ProjectSettings/GetDocumentLabelsSetting');
  }
  setDocumentLabelsSetting(enabled) {
    return this.http.post('../api/ProjectSettings/SetDocumentLabelsSetting', {
      enabled
    }).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_2__.tap)(() => this.documentLabelsChanged$.next(enabled)));
  }
  /** Le etichette del documento aperto, già nella lingua dell'interfaccia (sola lettura dei metadati). */
  getDocumentLabels(projectPath, path) {
    return this.http.get('../api/okf/labels', {
      params: {
        projectPath,
        path
      }
    });
  }
  getStickyScrollSetting() {
    return this.http.get('../api/ProjectSettings/GetStickyScrollSetting');
  }
  setStickyScrollSetting(enabled) {
    return this.http.post('../api/ProjectSettings/SetStickyScrollSetting', {
      enabled
    });
  }
  getLinkIndexingSetting(projectPath) {
    const url = '../api/ProjectSettings/GetLinkIndexingSetting';
    return this.http.get(url, {
      params: {
        projectPath
      }
    });
  }
  setLinkIndexingSetting(enabled, projectPath) {
    const url = '../api/ProjectSettings/SetLinkIndexingSetting';
    return this.http.post(url, {
      enabled,
      projectPath
    });
  }
  getPlantUmlKeepOriginalColorsSetting(projectPath) {
    const url = '../api/ProjectSettings/GetPlantUmlKeepOriginalColorsSetting';
    return this.http.get(url, {
      params: {
        projectPath
      }
    });
  }
  setPlantUmlKeepOriginalColorsSetting(enabled, projectPath) {
    const url = '../api/ProjectSettings/SetPlantUmlKeepOriginalColorsSetting';
    return this.http.post(url, {
      enabled,
      projectPath
    });
  }
  /** Gruppi di funzionalità MCP del progetto: quali esistono, quanto pesano, quali sono accesi. */
  getMcpToolGroups(projectPath) {
    const url = '../api/ProjectSettings/GetMcpToolGroups';
    return this.http.get(url, {
      params: {
        projectPath
      }
    });
  }
  /** Salva i gruppi accesi. Quelli obbligatori li aggiunge il backend. */
  setMcpToolGroups(groups, projectPath) {
    const url = '../api/ProjectSettings/SetMcpToolGroups';
    return this.http.post(url, {
      groups,
      projectPath
    });
  }
  /** Il motore di MarkAgent per questo progetto, e se segue l'ambiente o no. */
  getMarkAgentEngine(projectPath) {
    const url = '../api/ProjectSettings/GetMarkAgentEngine';
    return this.http.get(url, {
      params: {
        projectPath
      }
    });
  }
  /**
   * Scollega il motore dall'ambiente, o lo ricollega passando null. Non tocca il
   * .development.yml: cambiare l'ambiente è `setHarness`, perché quel file è committato.
   */
  setMarkAgentEngine(engine, projectPath) {
    const url = '../api/ProjectSettings/SetMarkAgentEngine';
    return this.http.post(url, {
      engine,
      projectPath
    });
  }
  /**
   * Modello Copilot della chat per questo progetto. null = lo sceglie il CLI.
   */
  setCopilotChatModelSetting(modelId, projectPath) {
    const url = '../api/ProjectSettings/SetCopilotChatModelSetting';
    return this.http.post(url, {
      modelId,
      projectPath
    });
  }
  /**
   * La chat di MarkAgent può leggere pagine web in questo progetto: scelta di questo utente (userdb), spenta di default.
   */
  getChatWebAccessSetting(projectPath) {
    const url = '../api/ProjectSettings/GetChatWebAccessSetting';
    return this.http.get(url, {
      params: {
        projectPath
      }
    });
  }
  setChatWebAccessSetting(enabled, projectPath) {
    const url = '../api/ProjectSettings/SetChatWebAccessSetting';
    return this.http.post(url, {
      enabled,
      projectPath
    });
  }
  /**
   * Modello di Claude Code per MarkAgent in questo progetto: un id dell'elenco del CLI.
   * null = mai scelto (la chat usa sonnet).
   */
  setClaudeCodeChatModelSetting(modelId, projectPath) {
    const url = '../api/ProjectSettings/SetClaudeCodeChatModelSetting';
    return this.http.post(url, {
      modelId,
      projectPath
    });
  }
  /**
   * Isolamento worktree: preferenza di QUESTA macchina (UserDB), non del repo — costa spazio
   * disco locale, quindi non si impone al team via git come le altre opzioni della città.
   */
  getAgentWorktreesSetting(projectPath) {
    return this.http.get('../api/ProjectSettings/GetAgentWorktreesSetting', {
      params: {
        projectPath
      }
    });
  }
  /** `slots` assente = lascia il numero com'è; `null` = torna al default. */
  setAgentWorktreesSetting(enabled, projectPath, slots) {
    return this.http.post('../api/ProjectSettings/SetAgentWorktreesSetting', {
      enabled,
      projectPath,
      slots
    });
  }
  /**
   * Che cosa il grafo del codice fa da solo, per questo progetto su questa macchina (due scelte separate, spente di
   * partenza): `enabled` = la scansione del codice (all'apertura e dopo ogni turno di MarkAgent); `loadEnabled` = il
   * caricamento in Fuseki degli script già salvati (all'apertura e quando cambiano), che avvia Java.
   */
  getCodeGraphAutoScanSetting(projectPath) {
    return this.http.get('../api/ProjectSettings/GetCodeGraphAutoScanSetting', {
      params: {
        projectPath
      }
    });
  }
  /** Si manda solo la scelta che cambia. */
  setCodeGraphAutoScanSetting(change, projectPath) {
    return this.http.post('../api/ProjectSettings/SetCodeGraphAutoScanSetting', {
      ...change,
      projectPath
    });
  }
  getTextIndexingSetting(projectPath) {
    const url = '../api/ProjectSettings/GetTextIndexingSetting';
    return this.http.get(url, {
      params: {
        projectPath
      }
    });
  }
  /**
   * Modello di opencode per MarkAgent in questo progetto, scritto `provider/modello`.
   * null = mai scelto, decide il server.
   */
  setOpenCodeChatModelSetting(modelId, projectPath) {
    const url = '../api/ProjectSettings/SetOpenCodeChatModelSetting';
    return this.http.post(url, {
      modelId,
      projectPath
    });
  }
  /** Il modello di Codex per MarkAgent in questo progetto; null = il predefinito dell'account. */
  setCodexChatModelSetting(modelId, projectPath) {
    const url = '../api/ProjectSettings/SetCodexChatModelSetting';
    return this.http.post(url, {
      modelId,
      projectPath
    });
  }
  setTextIndexingSetting(enabled, extensions, projectPath) {
    const url = '../api/ProjectSettings/SetTextIndexingSetting';
    return this.http.post(url, {
      enabled,
      extensions,
      projectPath
    });
  }
  getHarness(projectPath) {
    return this.http.get('../api/ProjectSettings/GetHarness', {
      params: {
        projectPath
      }
    });
  }
  /**
   * Cambia l'harness e installa subito i file dove il nuovo harness li vuole.
   * Non rimuove quelli del precedente: sono file in un repository, possibilmente
   * personalizzati — la pulizia resta una scelta esplicita dell'utente.
   */
  setHarness(target, projectPath) {
    return this.http.post('../api/ProjectSettings/SetHarness', {
      target,
      projectPath
    });
  }
  /** Il modello predefinito del progetto, scritto in .development.yml accanto al motore (vuoto = default del motore). */
  setHarnessModel(target, model, projectPath) {
    return this.http.post('../api/ProjectSettings/SetHarness', {
      target,
      projectPath,
      model,
      changeModel: true
    });
  }
  /** Forces a full rebuild of the separate text index only (POST api/mdfiles/ReindexTextFiles). */
  reindexTextFiles(connectionId) {
    const url = '../api/mdfiles/ReindexTextFiles?connectionId=' + encodeURIComponent(connectionId || '');
    return this.http.post(url, {});
  }
  // RAG Settings
  getRagStatus() {
    const url = '../api/Rag/status';
    return this.http.get(url);
  }
  enableRag() {
    const url = '../api/Rag/enable';
    return this.http.post(url, {});
  }
  disableRag() {
    const url = '../api/Rag/disable';
    return this.http.post(url, {});
  }
  reindexRag(projectPath) {
    const url = '../api/Rag/reindex';
    return this.http.post(url, {
      projectPath
    });
  }
  /** Full project reindex: ignores the incremental fingerprints (links, FTS, embeddings). */
  reindexProject(connectionId) {
    const url = `../api/mdfiles/ReindexProject?ConnectionId=${connectionId}`;
    return this.http.post(url, {});
  }
  clearRagIndex(projectPath) {
    const url = '../api/Rag/clear';
    return this.http.post(url, {
      projectPath
    });
  }
  indexRagFile(filePath, projectPath, forceReindex = false) {
    const url = '../api/Rag/index-file';
    return this.http.post(url, {
      filePath,
      projectPath,
      forceReindex
    });
  }
  indexRagDirectory(directoryPath, projectPath, forceReindex = false) {
    const url = '../api/Rag/index-directory';
    return this.http.post(url, {
      directoryPath,
      projectPath,
      forceReindex
    });
  }
  // ============================================================
  //   Agent City / Federation activation (.development.yml, §12.4)
  // ============================================================
  getAgentCity(projectPath) {
    return this.http.get('../api/MdProjects/AgentCity', {
      params: {
        path: projectPath
      }
    });
  }
  /** I template da cui viene il progetto: le righe «templates:» di .development.yml. */
  getTemplates(projectPath) {
    return this.http.get('../api/MdProjects/Templates', {
      params: {
        path: projectPath
      }
    });
  }
  /** «Aggiungi un metodo»: unisce il template al progetto con un commit; 400 { error } se non si può. */
  addTemplate(projectPath, templateUrl, language, example) {
    return this.http.post('../api/MdProjects/AddTemplate', {
      path: projectPath,
      templateUrl,
      language,
      example,
      mdeVersion: _environments_version__WEBPACK_IMPORTED_MODULE_0__.versionInfo.version
    });
  }
  /** «Scarica la teoria» di un template del progetto, con un commit; 400 { error } se non si può. */
  addTheory(projectPath, id) {
    return this.http.post('../api/MdProjects/AddTheory', {
      path: projectPath,
      id
    });
  }
  /** Stacca il progetto da un template, per sempre. */
  detachTemplate(projectPath, id) {
    return this.http.post('../api/MdProjects/DetachTemplate', {
      path: projectPath,
      id
    });
  }
  /** «Accendi la città» (C6), o solo la sua documentazione se è già accesa: un commit; 400 { error } se non si può. */
  enableAgentCity(projectPath, guide, language) {
    return this.http.post('../api/MdProjects/EnableAgentCity', {
      path: projectPath,
      guide,
      language
    });
  }
  /** Le regole delle schede degli agenti, uguali per il team (.development.yml, agentCards). */
  /** Il gruppo okf: di .development.yml: attivo per il team, e se il progetto è nato OKF. */
  getOkfSettings(projectPath) {
    return this.http.get('../api/okf/settings', {
      params: {
        projectPath
      }
    });
  }
  setOkfEnabled(projectPath, enabled) {
    return this.http.post('../api/okf/settings', {
      enabled
    }, {
      params: {
        projectPath
      }
    }).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_2__.tap)(() => this.okfChanged$.next()));
  }
  /** Gli attributi OKF di un documento e i tipi già usati nel progetto. */
  getOkfDocument(projectPath, path) {
    return this.http.get('../api/okf/document', {
      params: {
        projectPath,
        path
      }
    });
  }
  saveOkfDocument(projectPath, request) {
    return this.http.post('../api/okf/document', request, {
      params: {
        projectPath
      }
    });
  }
  /** La verifica di conformità a OKF, di sola lettura; max = quante righe elencare. */
  checkOkf(projectPath, max) {
    return this.http.get('../api/okf/check', {
      params: {
        projectPath,
        max: String(max)
      }
    });
  }
  /** La prova a secco della migrazione a OKF: che cosa cambierebbe, senza scrivere nulla. */
  previewOkfMigration(projectPath, max) {
    return this.http.get('../api/okf/migration/preview', {
      params: {
        projectPath,
        max: String(max)
      }
    });
  }
  /** La migrazione a OKF: scrive i documenti su un ramo nuovo, in una sola registrazione. */
  applyOkfMigration(projectPath) {
    return this.http.post('../api/okf/migration/apply', null, {
      params: {
        projectPath
      }
    }).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_2__.tap)(() => this.okfChanged$.next()));
  }
  /** Il ramo in cui si è, quelli da cui può partire una migrazione e le migrazioni ancora da concludere. */
  getOkfMigrationState(projectPath) {
    return this.http.get('../api/okf/migration/state', {
      params: {
        projectPath
      }
    });
  }
  /** Porta il progetto sul ramo da cui partire, solo senza modifiche non registrate. */
  startOkfMigrationFrom(projectPath, branch) {
    return this.http.post('../api/okf/migration/start-from', {
      branch
    }, {
      params: {
        projectPath
      }
    }).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_2__.tap)(() => this.okfChanged$.next()));
  }
  /** «Unisci» (al ramo di partenza) o «Abbandona»: in tutti e due i casi il progetto torna al ramo di partenza. */
  endOkfMigration(projectPath, how, body) {
    return this.http.post(`../api/okf/migration/${how}`, body, {
      params: {
        projectPath
      }
    }).pipe((0,rxjs_operators__WEBPACK_IMPORTED_MODULE_2__.tap)(() => this.okfChanged$.next()));
  }
  getAgentCards(projectPath) {
    return this.http.get('../api/MdProjects/AgentCards', {
      params: {
        path: projectPath
      }
    });
  }
  setAgentCards(projectPath, requireToolsAndRuntime) {
    return this.http.post('../api/MdProjects/SetAgentCards', {
      requireToolsAndRuntime
    }, {
      params: {
        path: projectPath
      }
    });
  }
  setAgentCity(projectPath, body) {
    return this.http.post('../api/MdProjects/SetAgentCity', body, {
      params: {
        path: projectPath
      }
    });
  }
  // ------------------------------------------------------------
  //   Relay della federazione: indirizzo + API key, PER PROGETTO.
  //   La chiave non attraversa mai il filo in uscita dal server:
  //   il GET dice solo se c'è e da dove arriva.
  // ------------------------------------------------------------
  getRelaySettings(projectPath) {
    return this.http.get('../api/MdProjects/RelaySettings', {
      params: {
        path: projectPath
      }
    });
  }
  setRelaySettings(projectPath, body) {
    return this.http.post('../api/MdProjects/SetRelaySettings', body, {
      params: {
        path: projectPath
      }
    });
  }
  testRelaySettings(projectPath) {
    return this.http.post('../api/MdProjects/TestRelaySettings', {}, {
      params: {
        path: projectPath
      }
    });
  }
  // ============================================================
  //   Knowledge Graph (Neo4j) settings + sync
  // ============================================================
  getKgSettings(projectId) {
    return this.http.get(`../api/kg/settings/${encodeURIComponent(projectId)}`);
  }
  saveKgSettings(projectId, body) {
    return this.http.put(`../api/kg/settings/${encodeURIComponent(projectId)}`, body);
  }
  testKgConnection(body) {
    return this.http.post('../api/kg/test-connection', body);
  }
  syncKgProject(projectId) {
    return this.http.post('../api/kg/ingest/project', {
      projectId
    });
  }
  syncKgFolder(projectId, relativeFolderPath) {
    return this.http.post('../api/kg/ingest/folder', {
      projectId,
      relativeFolderPath
    });
  }
  syncKgFile(projectId, relativeKgPath) {
    return this.http.post('../api/kg/ingest/file', {
      projectId,
      relativeKgPath
    });
  }
  resetKg(projectId) {
    return this.http.post('../api/kg/reset', {
      projectId,
      confirm: true
    });
  }
  getKgState(projectId) {
    return this.http.get(`../api/kg/state/${encodeURIComponent(projectId)}`);
  }
  // ============================================================
  //   Apache Jena Fuseki settings (parallelo a KG/Neo4j)
  // ============================================================
  getFusekiSettings(projectId) {
    return this.http.get(`../api/fs/settings/${encodeURIComponent(projectId)}`);
  }
  saveFusekiSettings(projectId, body) {
    return this.http.put(`../api/fs/settings/${encodeURIComponent(projectId)}`, body);
  }
  testFusekiConnection(body) {
    return this.http.post('../api/fs/test-connection', body);
  }
  ensureFusekiDataset(projectId) {
    return this.http.post('../api/fs/ensure-dataset', {
      projectId
    });
  }
  // ============================================================
  //   Atlassian (Jira/Confluence) settings
  //   Shared config (base url, project keys, planning folder) -> .development.yml
  //   Personal token -> UserDB (encrypted). Both saved in one PUT.
  // ============================================================
  getAtlassianSettings(projectId) {
    return this.http.get(`../api/atlassian/settings/${encodeURIComponent(projectId)}`);
  }
  saveAtlassianSettings(projectId, body) {
    return this.http.put(`../api/atlassian/settings/${encodeURIComponent(projectId)}`, body);
  }
  testAtlassianConnection(body) {
    return this.http.post('../api/atlassian/test-connection', body);
  }
  // ============================================================
  //   Redmine (sprint 2026-10-27-Redmine)
  //   Indirizzo, progetti e formato del testo -> .development.yml; chiave API -> UserDB cifrata.
  // ============================================================
  getRedmineSettings(projectId) {
    return this.http.get(`../api/redmine/settings/${encodeURIComponent(projectId)}`);
  }
  saveRedmineSettings(projectId, body) {
    return this.http.put(`../api/redmine/settings/${encodeURIComponent(projectId)}`, body);
  }
  testRedmineConnection(body) {
    return this.http.post('../api/redmine/test-connection', body);
  }
  static {
    this.ɵfac = function ProjectSettingsService_Factory(t) {
      return new (t || ProjectSettingsService)(_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵinject"](_angular_common_http__WEBPACK_IMPORTED_MODULE_4__.HttpClient));
    };
  }
  static {
    this.ɵprov = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_3__["ɵɵdefineInjectable"]({
      token: ProjectSettingsService,
      factory: ProjectSettingsService.ɵfac,
      providedIn: 'root'
    });
  }
}

/***/ }),

/***/ 9811:
/*!*****************************************!*\
  !*** ./src/app/services/p2p.service.ts ***!
  \*****************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "P2PService": () => (/* binding */ P2PService)
/* harmony export */ });
/* harmony import */ var _home_carlo_Documents_sviluppo_MdExplorer_MdExplorer_client2_node_modules_babel_runtime_helpers_esm_asyncToGenerator_js__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! ./node_modules/@babel/runtime/helpers/esm/asyncToGenerator.js */ 1670);
/* harmony import */ var _signalR_signalr_timeouts__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! ../signalR/signalr-timeouts */ 367);
/* harmony import */ var _microsoft_signalr__WEBPACK_IMPORTED_MODULE_2__ = __webpack_require__(/*! @microsoft/signalr */ 3509);
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_3__ = __webpack_require__(/*! rxjs */ 6317);
/* harmony import */ var rxjs__WEBPACK_IMPORTED_MODULE_4__ = __webpack_require__(/*! rxjs */ 228);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_5__ = __webpack_require__(/*! @angular/core */ 2560);
/* harmony import */ var _angular_common_http__WEBPACK_IMPORTED_MODULE_6__ = __webpack_require__(/*! @angular/common/http */ 8987);






class P2PService {
  constructor(http) {
    this.http = http;
    this.hubConnection = null;
    this.baseUrl = '/api/P2P';
    // Observables for state
    this._status$ = new rxjs__WEBPACK_IMPORTED_MODULE_3__.BehaviorSubject(null);
    this.status$ = this._status$.asObservable();
    this._transfers$ = new rxjs__WEBPACK_IMPORTED_MODULE_3__.BehaviorSubject([]);
    this.transfers$ = this._transfers$.asObservable();
    this._transferProgress$ = new rxjs__WEBPACK_IMPORTED_MODULE_4__.Subject();
    this.transferProgress$ = this._transferProgress$.asObservable();
    this._transferComplete$ = new rxjs__WEBPACK_IMPORTED_MODULE_4__.Subject();
    this.transferComplete$ = this._transferComplete$.asObservable();
    this._transferError$ = new rxjs__WEBPACK_IMPORTED_MODULE_4__.Subject();
    this.transferError$ = this._transferError$.asObservable();
    // New observables for peer activity feedback
    this._peerConnected$ = new rxjs__WEBPACK_IMPORTED_MODULE_4__.Subject();
    this.peerConnected$ = this._peerConnected$.asObservable();
    this._uploadActivity$ = new rxjs__WEBPACK_IMPORTED_MODULE_4__.Subject();
    this.uploadActivity$ = this._uploadActivity$.asObservable();
    // Aggregated state for UI widget
    this._activeUploads$ = new rxjs__WEBPACK_IMPORTED_MODULE_3__.BehaviorSubject(0);
    this.activeUploads$ = this._activeUploads$.asObservable();
    this._totalPeers$ = new rxjs__WEBPACK_IMPORTED_MODULE_3__.BehaviorSubject(0);
    this.totalPeers$ = this._totalPeers$.asObservable();
    this._isAvailable$ = new rxjs__WEBPACK_IMPORTED_MODULE_3__.BehaviorSubject(false);
    this.isAvailable$ = this._isAvailable$.asObservable();
    // Don't call checkAvailability() here — it fires before SignalR is ready
    // and causes 404 noise if the P2P Premium module is not loaded.
    // It's called explicitly by ProjectsComponent.ngOnInit() instead.
  }
  /**
   * Check if P2P service is available (Premium module loaded and Electron plugin running)
   */
  checkAvailability() {
    this.http.get(`${this.baseUrl}/status`).subscribe({
      next: status => {
        this._status$.next(status);
        this._isAvailable$.next(status?.enabled || false);
        if (status?.enabled) {
          this.initializeSignalR();
          this.refreshTransfers();
          // Auto-restore seeding for all projects with P2P files
          this.autoRestoreAll();
        }
      },
      error: () => {
        this._isAvailable$.next(false);
        this._status$.next(null);
      }
    });
  }
  /**
   * Auto-restore seeding for all projects that have P2P metadata
   * Called automatically when P2P service becomes available
   */
  autoRestoreAll() {
    // First get all projects from MdExplorer
    this.http.get('../api/MdProjects/GetProjects').subscribe({
      next: projects => {
        if (projects && projects.length > 0) {
          // Send to P2P plugin to restore seeding
          this.http.post(`${this.baseUrl}/auto-restore-all`, {
            projects
          }).subscribe({
            next: result => {
              if (result.restored > 0) {
                console.log(`[P2P] Auto-restored ${result.restored} files from ${result.withP2P} projects`);
                this.refreshTransfers();
              }
            },
            error: err => {
              console.error('[P2P] Auto-restore error:', err);
            }
          });
        }
      },
      error: err => {
        console.error('[P2P] Failed to get projects for auto-restore:', err);
      }
    });
  }
  initializeSignalR() {
    if (this.hubConnection) {
      return; // Already initialized
    }
    this.hubConnection = (0,_signalR_signalr_timeouts__WEBPACK_IMPORTED_MODULE_1__.applySignalrTimeouts)(new _microsoft_signalr__WEBPACK_IMPORTED_MODULE_2__.HubConnectionBuilder().withUrl('/signalr/p2p').configureLogging(_microsoft_signalr__WEBPACK_IMPORTED_MODULE_2__.LogLevel.Information).withAutomaticReconnect().build());
    // Setup event handlers
    this.hubConnection.on('TransferProgress', transfer => {
      this._transferProgress$.next(transfer);
      this.updateTransferInList(transfer);
    });
    this.hubConnection.on('TransferComplete', transfer => {
      this._transferComplete$.next(transfer);
      this.updateTransferInList(transfer);
    });
    this.hubConnection.on('TransferError', data => {
      this._transferError$.next(data);
    });
    // Peer connected event - when a remote peer connects to download from us
    this.hubConnection.on('PeerConnected', data => {
      console.log('[P2PService] Peer connected:', data);
      this._peerConnected$.next(data);
      this._totalPeers$.next(data.numPeers);
    });
    // Upload activity event - periodic updates while uploading
    this.hubConnection.on('UploadActivity', data => {
      console.log('[P2PService] Upload activity:', data);
      this._uploadActivity$.next(data);
      this._totalPeers$.next(data.numPeers);
      // Count active uploads (those with speed > 0)
      if (data.uploadSpeed > 0) {
        this._activeUploads$.next(1); // Simplified: at least one active
      }
    });
    // Start connection
    this.startConnection();
  }
  startConnection() {
    var _this = this;
    return (0,_home_carlo_Documents_sviluppo_MdExplorer_MdExplorer_client2_node_modules_babel_runtime_helpers_esm_asyncToGenerator_js__WEBPACK_IMPORTED_MODULE_0__["default"])(function* () {
      if (!_this.hubConnection) return;
      try {
        yield _this.hubConnection.start();
        console.log('[P2PService] SignalR connection established');
        // Subscribe to all transfer updates
        yield _this.hubConnection.invoke('SubscribeToAllTransfers');
      } catch (err) {
        console.error('[P2PService] Error establishing SignalR connection:', err);
        setTimeout(() => _this.startConnection(), 5000);
      }
    })();
  }
  updateTransferInList(transfer) {
    const transfers = this._transfers$.value;
    const index = transfers.findIndex(t => t.infoHash === transfer.infoHash);
    if (index >= 0) {
      transfers[index] = transfer;
    } else {
      transfers.push(transfer);
    }
    this._transfers$.next([...transfers]);
  }
  // API Methods
  /**
   * Get P2P service status
   */
  getStatus() {
    return this.http.get(`${this.baseUrl}/status`);
  }
  /**
   * Get P2P health check
   */
  getHealth() {
    return this.http.get(`${this.baseUrl}/health`);
  }
  /**
   * Get tracker connectivity status
   * Returns information about whether the tracker is reachable and authenticated
   */
  getTrackerStatus() {
    return this.http.get(`${this.baseUrl}/tracker-status`);
  }
  /**
   * Get P2P statistics
   */
  getStats() {
    return this.http.get(`${this.baseUrl}/stats`);
  }
  /**
   * Get all active transfers
   */
  getTransfers() {
    return this.http.get(`${this.baseUrl}/transfers`);
  }
  /**
   * Refresh the transfers list
   */
  refreshTransfers() {
    this.getTransfers().subscribe({
      next: transfers => {
        this._transfers$.next(transfers);
      },
      error: err => {
        console.error('[P2PService] Error fetching transfers:', err);
      }
    });
  }
  /**
   * Get a specific transfer by info hash
   */
  getTransfer(infoHash) {
    return this.http.get(`${this.baseUrl}/transfers/${infoHash}`);
  }
  /**
   * Share a file via P2P
   * @param filePath Full path to the file to share
   * @param name Optional display name
   */
  shareFile(filePath, name) {
    return this.http.post(`${this.baseUrl}/share`, {
      filePath,
      name
    });
  }
  /**
   * Download from a magnet link
   * @param magnetUri Magnet URI to download
   * @param destPath Optional destination path
   */
  download(magnetUri, destPath) {
    return this.http.post(`${this.baseUrl}/download`, {
      magnetUri,
      destPath
    });
  }
  /**
   * Pause a transfer
   */
  pauseTransfer(infoHash) {
    return this.http.post(`${this.baseUrl}/transfers/${infoHash}/pause`, {});
  }
  /**
   * Resume a transfer
   */
  resumeTransfer(infoHash) {
    return this.http.post(`${this.baseUrl}/transfers/${infoHash}/resume`, {});
  }
  /**
   * Stop and remove a transfer
   * @param deleteFiles Whether to delete the downloaded files
   */
  stopTransfer(infoHash, deleteFiles = false) {
    return this.http.delete(`${this.baseUrl}/transfers/${infoHash}?deleteFiles=${deleteFiles}`);
  }
  /**
   * Parse a magnet URI to get info before downloading
   */
  parseMagnet(magnetUri) {
    return this.http.post(`${this.baseUrl}/parse-magnet`, {
      magnetUri
    });
  }
  /**
   * Copy a file to .p2pshare/files/, start seeding it, and append a P2P link to the markdown document.
   * This is the main method for the "Add file to share via P2P" feature.
   * @param sourcePath Full path to the source file to copy and share
   * @param documentPath Full path to the markdown document where the link will be appended
   */
  copyAndShareFile(sourcePath, documentPath) {
    return this.http.post(`${this.baseUrl}/copy-and-share`, {
      sourcePath,
      documentPath
    });
  }
  /**
   * Check if a file exists at a relative path within the project
   * @param path Relative path to check (e.g., ".p2pshare/files/video.mp4")
   * @param projectPath Full path to the project root
   */
  checkFile(path, projectPath) {
    return this.http.get(`${this.baseUrl}/check-file?path=${encodeURIComponent(path)}&projectPath=${encodeURIComponent(projectPath)}`);
  }
  /**
   * Get peer status for a specific torrent by infoHash.
   * Returns number of peers, download/upload speeds, and transfer status.
   * @param infoHash The torrent info hash
   */
  getPeerStatus(infoHash) {
    return this.http.get(`${this.baseUrl}/peer-status/${infoHash}`);
  }
  /**
   * Get P2P metadata for a project.
   * Returns the contents of .p2pshare/metadata.json if it exists.
   * @param projectPath Full path to the project root
   */
  getMetadata(projectPath) {
    return this.http.get(`${this.baseUrl}/metadata?projectPath=${encodeURIComponent(projectPath)}`);
  }
  /**
   * Get P2P info for a specific file by filename.
   * Returns magnetUri, infoHash, size from metadata.json.
   * @param filename The filename to look up
   * @param projectPath Full path to the project root
   */
  getFileInfo(filename, projectPath) {
    return this.http.get(`${this.baseUrl}/file-info/${encodeURIComponent(filename)}?projectPath=${encodeURIComponent(projectPath)}`);
  }
  /**
   * Get all projects that have P2P sharing enabled, along with their metadata.
   * Accepts a list of projects and returns only those that have .p2pshare/metadata.json.
   * Used by the P2P Manager to show files organized by project.
   * @param projects List of projects with id, name, and path
   */
  getProjectsWithP2P(projects) {
    return this.http.post(`${this.baseUrl}/projects-with-p2p`, {
      projects
    });
  }
  /**
   * Restore seeding for all files in a project's metadata.json.
   * Called when opening a project to resume P2P sharing.
   * @param projectPath Full path to the project root
   */
  restoreSeeding(projectPath) {
    return this.http.post(`${this.baseUrl}/restore-seeding`, {
      projectPath
    });
  }
  /**
   * Format bytes to human readable string
   */
  formatBytes(bytes, decimals = 2) {
    if (bytes === 0) return '0 B';
    const k = 1024;
    const dm = decimals < 0 ? 0 : decimals;
    const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
    const i = Math.floor(Math.log(bytes) / Math.log(k));
    return parseFloat((bytes / Math.pow(k, i)).toFixed(dm)) + ' ' + sizes[i];
  }
  /**
   * Format speed to human readable string
   */
  formatSpeed(bytesPerSecond) {
    return this.formatBytes(bytesPerSecond) + '/s';
  }
  /**
   * Format ETA to human readable string
   */
  formatEta(seconds) {
    if (seconds <= 0 || !isFinite(seconds)) return '--';
    const hours = Math.floor(seconds / 3600);
    const minutes = Math.floor(seconds % 3600 / 60);
    const secs = Math.floor(seconds % 60);
    if (hours > 0) {
      return `${hours}h ${minutes}m`;
    } else if (minutes > 0) {
      return `${minutes}m ${secs}s`;
    } else {
      return `${secs}s`;
    }
  }
  ngOnDestroy() {
    if (this.hubConnection) {
      this.hubConnection.stop();
    }
  }
  static {
    this.ɵfac = function P2PService_Factory(t) {
      return new (t || P2PService)(_angular_core__WEBPACK_IMPORTED_MODULE_5__["ɵɵinject"](_angular_common_http__WEBPACK_IMPORTED_MODULE_6__.HttpClient));
    };
  }
  static {
    this.ɵprov = /*@__PURE__*/_angular_core__WEBPACK_IMPORTED_MODULE_5__["ɵɵdefineInjectable"]({
      token: P2PService,
      factory: P2PService.ɵfac,
      providedIn: 'root'
    });
  }
}

/***/ }),

/***/ 9862:
/*!*************************************************************************************!*\
  !*** ./node_modules/angular-animations/__ivy_ngcc__/fesm2015/angular-animations.js ***!
  \*************************************************************************************/
/***/ ((__unused_webpack_module, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "animateChildrenOnLeaveAnimation": () => (/* binding */ animateChildrenOnLeaveAnimation),
/* harmony export */   "bounceAnimation": () => (/* binding */ bounceAnimation),
/* harmony export */   "bounceInAnimation": () => (/* binding */ bounceInAnimation),
/* harmony export */   "bounceInDownAnimation": () => (/* binding */ bounceInDownAnimation),
/* harmony export */   "bounceInDownOnEnterAnimation": () => (/* binding */ bounceInDownOnEnterAnimation),
/* harmony export */   "bounceInLeftAnimation": () => (/* binding */ bounceInLeftAnimation),
/* harmony export */   "bounceInLeftOnEnterAnimation": () => (/* binding */ bounceInLeftOnEnterAnimation),
/* harmony export */   "bounceInOnEnterAnimation": () => (/* binding */ bounceInOnEnterAnimation),
/* harmony export */   "bounceInRightAnimation": () => (/* binding */ bounceInRightAnimation),
/* harmony export */   "bounceInRightOnEnterAnimation": () => (/* binding */ bounceInRightOnEnterAnimation),
/* harmony export */   "bounceInUpAnimation": () => (/* binding */ bounceInUpAnimation),
/* harmony export */   "bounceInUpOnEnterAnimation": () => (/* binding */ bounceInUpOnEnterAnimation),
/* harmony export */   "bounceOnEnterAnimation": () => (/* binding */ bounceOnEnterAnimation),
/* harmony export */   "bounceOutAnimation": () => (/* binding */ bounceOutAnimation),
/* harmony export */   "bounceOutDownAnimation": () => (/* binding */ bounceOutDownAnimation),
/* harmony export */   "bounceOutDownOnLeaveAnimation": () => (/* binding */ bounceOutDownOnLeaveAnimation),
/* harmony export */   "bounceOutLeftAnimation": () => (/* binding */ bounceOutLeftAnimation),
/* harmony export */   "bounceOutLeftOnLeaveAnimation": () => (/* binding */ bounceOutLeftOnLeaveAnimation),
/* harmony export */   "bounceOutOnLeaveAnimation": () => (/* binding */ bounceOutOnLeaveAnimation),
/* harmony export */   "bounceOutRightAnimation": () => (/* binding */ bounceOutRightAnimation),
/* harmony export */   "bounceOutRightOnLeaveAnimation": () => (/* binding */ bounceOutRightOnLeaveAnimation),
/* harmony export */   "bounceOutUpAnimation": () => (/* binding */ bounceOutUpAnimation),
/* harmony export */   "bounceOutUpOnLeaveAnimation": () => (/* binding */ bounceOutUpOnLeaveAnimation),
/* harmony export */   "collapseAnimation": () => (/* binding */ collapseAnimation),
/* harmony export */   "collapseHorizontallyAnimation": () => (/* binding */ collapseHorizontallyAnimation),
/* harmony export */   "collapseLeftOnLeaveAnimation": () => (/* binding */ collapseLeftOnLeaveAnimation),
/* harmony export */   "collapseOnLeaveAnimation": () => (/* binding */ collapseOnLeaveAnimation),
/* harmony export */   "expandOnEnterAnimation": () => (/* binding */ expandOnEnterAnimation),
/* harmony export */   "expandRightOnEnterAnimation": () => (/* binding */ expandRightOnEnterAnimation),
/* harmony export */   "fadeInAnimation": () => (/* binding */ fadeInAnimation),
/* harmony export */   "fadeInDownAnimation": () => (/* binding */ fadeInDownAnimation),
/* harmony export */   "fadeInDownBigAnimation": () => (/* binding */ fadeInDownBigAnimation),
/* harmony export */   "fadeInDownBigOnEnterAnimation": () => (/* binding */ fadeInDownBigOnEnterAnimation),
/* harmony export */   "fadeInDownOnEnterAnimation": () => (/* binding */ fadeInDownOnEnterAnimation),
/* harmony export */   "fadeInExpandOnEnterAnimation": () => (/* binding */ fadeInExpandOnEnterAnimation),
/* harmony export */   "fadeInExpandRightOnEnterAnimation": () => (/* binding */ fadeInExpandRightOnEnterAnimation),
/* harmony export */   "fadeInLeftAnimation": () => (/* binding */ fadeInLeftAnimation),
/* harmony export */   "fadeInLeftBigAnimation": () => (/* binding */ fadeInLeftBigAnimation),
/* harmony export */   "fadeInLeftBigOnEnterAnimation": () => (/* binding */ fadeInLeftBigOnEnterAnimation),
/* harmony export */   "fadeInLeftOnEnterAnimation": () => (/* binding */ fadeInLeftOnEnterAnimation),
/* harmony export */   "fadeInOnEnterAnimation": () => (/* binding */ fadeInOnEnterAnimation),
/* harmony export */   "fadeInRightAnimation": () => (/* binding */ fadeInRightAnimation),
/* harmony export */   "fadeInRightBigAnimation": () => (/* binding */ fadeInRightBigAnimation),
/* harmony export */   "fadeInRightBigOnEnterAnimation": () => (/* binding */ fadeInRightBigOnEnterAnimation),
/* harmony export */   "fadeInRightOnEnterAnimation": () => (/* binding */ fadeInRightOnEnterAnimation),
/* harmony export */   "fadeInUpAnimation": () => (/* binding */ fadeInUpAnimation),
/* harmony export */   "fadeInUpBigAnimation": () => (/* binding */ fadeInUpBigAnimation),
/* harmony export */   "fadeInUpBigOnEnterAnimation": () => (/* binding */ fadeInUpBigOnEnterAnimation),
/* harmony export */   "fadeInUpOnEnterAnimation": () => (/* binding */ fadeInUpOnEnterAnimation),
/* harmony export */   "fadeOutAnimation": () => (/* binding */ fadeOutAnimation),
/* harmony export */   "fadeOutCollapseLeftOnLeaveAnimation": () => (/* binding */ fadeOutCollapseLeftOnLeaveAnimation),
/* harmony export */   "fadeOutCollapseOnLeaveAnimation": () => (/* binding */ fadeOutCollapseOnLeaveAnimation),
/* harmony export */   "fadeOutDownAnimation": () => (/* binding */ fadeOutDownAnimation),
/* harmony export */   "fadeOutDownBigAnimation": () => (/* binding */ fadeOutDownBigAnimation),
/* harmony export */   "fadeOutDownBigOnLeaveAnimation": () => (/* binding */ fadeOutDownBigOnLeaveAnimation),
/* harmony export */   "fadeOutDownOnLeaveAnimation": () => (/* binding */ fadeOutDownOnLeaveAnimation),
/* harmony export */   "fadeOutLeftAnimation": () => (/* binding */ fadeOutLeftAnimation),
/* harmony export */   "fadeOutLeftBigAnimation": () => (/* binding */ fadeOutLeftBigAnimation),
/* harmony export */   "fadeOutLeftBigOnLeaveAnimation": () => (/* binding */ fadeOutLeftBigOnLeaveAnimation),
/* harmony export */   "fadeOutLeftOnLeaveAnimation": () => (/* binding */ fadeOutLeftOnLeaveAnimation),
/* harmony export */   "fadeOutOnLeaveAnimation": () => (/* binding */ fadeOutOnLeaveAnimation),
/* harmony export */   "fadeOutRightAnimation": () => (/* binding */ fadeOutRightAnimation),
/* harmony export */   "fadeOutRightBigAnimation": () => (/* binding */ fadeOutRightBigAnimation),
/* harmony export */   "fadeOutRightBigOnLeaveAnimation": () => (/* binding */ fadeOutRightBigOnLeaveAnimation),
/* harmony export */   "fadeOutRightOnLeaveAnimation": () => (/* binding */ fadeOutRightOnLeaveAnimation),
/* harmony export */   "fadeOutUpAnimation": () => (/* binding */ fadeOutUpAnimation),
/* harmony export */   "fadeOutUpBigAnimation": () => (/* binding */ fadeOutUpBigAnimation),
/* harmony export */   "fadeOutUpBigOnLeaveAnimation": () => (/* binding */ fadeOutUpBigOnLeaveAnimation),
/* harmony export */   "fadeOutUpOnLeaveAnimation": () => (/* binding */ fadeOutUpOnLeaveAnimation),
/* harmony export */   "flashAnimation": () => (/* binding */ flashAnimation),
/* harmony export */   "flashOnEnterAnimation": () => (/* binding */ flashOnEnterAnimation),
/* harmony export */   "flipAnimation": () => (/* binding */ flipAnimation),
/* harmony export */   "flipInXAnimation": () => (/* binding */ flipInXAnimation),
/* harmony export */   "flipInXOnEnterAnimation": () => (/* binding */ flipInXOnEnterAnimation),
/* harmony export */   "flipInYAnimation": () => (/* binding */ flipInYAnimation),
/* harmony export */   "flipInYOnEnterAnimation": () => (/* binding */ flipInYOnEnterAnimation),
/* harmony export */   "flipOnEnterAnimation": () => (/* binding */ flipOnEnterAnimation),
/* harmony export */   "flipOutXAnimation": () => (/* binding */ flipOutXAnimation),
/* harmony export */   "flipOutXOnLeaveAnimation": () => (/* binding */ flipOutXOnLeaveAnimation),
/* harmony export */   "flipOutYAnimation": () => (/* binding */ flipOutYAnimation),
/* harmony export */   "flipOutYOnLeaveAnimation": () => (/* binding */ flipOutYOnLeaveAnimation),
/* harmony export */   "headShakeAnimation": () => (/* binding */ headShakeAnimation),
/* harmony export */   "headShakeOnEnterAnimation": () => (/* binding */ headShakeOnEnterAnimation),
/* harmony export */   "heartBeatAnimation": () => (/* binding */ heartBeatAnimation),
/* harmony export */   "heartBeatOnEnterAnimation": () => (/* binding */ heartBeatOnEnterAnimation),
/* harmony export */   "hingeAnimation": () => (/* binding */ hingeAnimation),
/* harmony export */   "hingeOnLeaveAnimation": () => (/* binding */ hingeOnLeaveAnimation),
/* harmony export */   "hueRotateAnimation": () => (/* binding */ hueRotateAnimation),
/* harmony export */   "jackInTheBoxAnimation": () => (/* binding */ jackInTheBoxAnimation),
/* harmony export */   "jackInTheBoxOnEnterAnimation": () => (/* binding */ jackInTheBoxOnEnterAnimation),
/* harmony export */   "jelloAnimation": () => (/* binding */ jelloAnimation),
/* harmony export */   "jelloOnEnterAnimation": () => (/* binding */ jelloOnEnterAnimation),
/* harmony export */   "lightSpeedInAnimation": () => (/* binding */ lightSpeedInAnimation),
/* harmony export */   "lightSpeedInOnEnterAnimation": () => (/* binding */ lightSpeedInOnEnterAnimation),
/* harmony export */   "lightSpeedOutAnimation": () => (/* binding */ lightSpeedOutAnimation),
/* harmony export */   "lightSpeedOutOnLeaveAnimation": () => (/* binding */ lightSpeedOutOnLeaveAnimation),
/* harmony export */   "pulseAnimation": () => (/* binding */ pulseAnimation),
/* harmony export */   "pulseOnEnterAnimation": () => (/* binding */ pulseOnEnterAnimation),
/* harmony export */   "rollInAnimation": () => (/* binding */ rollInAnimation),
/* harmony export */   "rollInOnEnterAnimation": () => (/* binding */ rollInOnEnterAnimation),
/* harmony export */   "rollOutAnimation": () => (/* binding */ rollOutAnimation),
/* harmony export */   "rollOutOnLeaveAnimation": () => (/* binding */ rollOutOnLeaveAnimation),
/* harmony export */   "rotateAnimation": () => (/* binding */ rotateAnimation),
/* harmony export */   "rotateInAnimation": () => (/* binding */ rotateInAnimation),
/* harmony export */   "rotateInDownLeftAnimation": () => (/* binding */ rotateInDownLeftAnimation),
/* harmony export */   "rotateInDownLeftOnEnterAnimation": () => (/* binding */ rotateInDownLeftOnEnterAnimation),
/* harmony export */   "rotateInDownRightAnimation": () => (/* binding */ rotateInDownRightAnimation),
/* harmony export */   "rotateInDownRightOnEnterAnimation": () => (/* binding */ rotateInDownRightOnEnterAnimation),
/* harmony export */   "rotateInOnEnterAnimation": () => (/* binding */ rotateInOnEnterAnimation),
/* harmony export */   "rotateInUpLeftAnimation": () => (/* binding */ rotateInUpLeftAnimation),
/* harmony export */   "rotateInUpLeftOnEnterAnimation": () => (/* binding */ rotateInUpLeftOnEnterAnimation),
/* harmony export */   "rotateInUpRightAnimation": () => (/* binding */ rotateInUpRightAnimation),
/* harmony export */   "rotateInUpRightOnEnterAnimation": () => (/* binding */ rotateInUpRightOnEnterAnimation),
/* harmony export */   "rotateOutAnimation": () => (/* binding */ rotateOutAnimation),
/* harmony export */   "rotateOutDownLeftAnimation": () => (/* binding */ rotateOutDownLeftAnimation),
/* harmony export */   "rotateOutDownLeftOnLeaveAnimation": () => (/* binding */ rotateOutDownLeftOnLeaveAnimation),
/* harmony export */   "rotateOutDownRightAnimation": () => (/* binding */ rotateOutDownRightAnimation),
/* harmony export */   "rotateOutDownRightOnLeaveAnimation": () => (/* binding */ rotateOutDownRightOnLeaveAnimation),
/* harmony export */   "rotateOutOnLeaveAnimation": () => (/* binding */ rotateOutOnLeaveAnimation),
/* harmony export */   "rotateOutUpLeftAnimation": () => (/* binding */ rotateOutUpLeftAnimation),
/* harmony export */   "rotateOutUpLeftOnLeaveAnimation": () => (/* binding */ rotateOutUpLeftOnLeaveAnimation),
/* harmony export */   "rotateOutUpRightAnimation": () => (/* binding */ rotateOutUpRightAnimation),
/* harmony export */   "rotateOutUpRightOnLeaveAnimation": () => (/* binding */ rotateOutUpRightOnLeaveAnimation),
/* harmony export */   "rubberBandAnimation": () => (/* binding */ rubberBandAnimation),
/* harmony export */   "rubberBandOnEnterAnimation": () => (/* binding */ rubberBandOnEnterAnimation),
/* harmony export */   "shakeAnimation": () => (/* binding */ shakeAnimation),
/* harmony export */   "shakeOnEnterAnimation": () => (/* binding */ shakeOnEnterAnimation),
/* harmony export */   "slideInDownAnimation": () => (/* binding */ slideInDownAnimation),
/* harmony export */   "slideInDownOnEnterAnimation": () => (/* binding */ slideInDownOnEnterAnimation),
/* harmony export */   "slideInLeftAnimation": () => (/* binding */ slideInLeftAnimation),
/* harmony export */   "slideInLeftOnEnterAnimation": () => (/* binding */ slideInLeftOnEnterAnimation),
/* harmony export */   "slideInRightAnimation": () => (/* binding */ slideInRightAnimation),
/* harmony export */   "slideInRightOnEnterAnimation": () => (/* binding */ slideInRightOnEnterAnimation),
/* harmony export */   "slideInUpAnimation": () => (/* binding */ slideInUpAnimation),
/* harmony export */   "slideInUpOnEnterAnimation": () => (/* binding */ slideInUpOnEnterAnimation),
/* harmony export */   "slideOutDownAnimation": () => (/* binding */ slideOutDownAnimation),
/* harmony export */   "slideOutDownOnLeaveAnimation": () => (/* binding */ slideOutDownOnLeaveAnimation),
/* harmony export */   "slideOutLeftAnimation": () => (/* binding */ slideOutLeftAnimation),
/* harmony export */   "slideOutLeftOnLeaveAnimation": () => (/* binding */ slideOutLeftOnLeaveAnimation),
/* harmony export */   "slideOutRightAnimation": () => (/* binding */ slideOutRightAnimation),
/* harmony export */   "slideOutRightOnLeaveAnimation": () => (/* binding */ slideOutRightOnLeaveAnimation),
/* harmony export */   "slideOutUpAnimation": () => (/* binding */ slideOutUpAnimation),
/* harmony export */   "slideOutUpOnLeaveAnimation": () => (/* binding */ slideOutUpOnLeaveAnimation),
/* harmony export */   "swingAnimation": () => (/* binding */ swingAnimation),
/* harmony export */   "swingOnEnterAnimation": () => (/* binding */ swingOnEnterAnimation),
/* harmony export */   "tadaAnimation": () => (/* binding */ tadaAnimation),
/* harmony export */   "tadaOnEnterAnimation": () => (/* binding */ tadaOnEnterAnimation),
/* harmony export */   "wobbleAnimation": () => (/* binding */ wobbleAnimation),
/* harmony export */   "wobbleOnEnterAnimation": () => (/* binding */ wobbleOnEnterAnimation),
/* harmony export */   "zoomInAnimation": () => (/* binding */ zoomInAnimation),
/* harmony export */   "zoomInDownAnimation": () => (/* binding */ zoomInDownAnimation),
/* harmony export */   "zoomInDownOnEnterAnimation": () => (/* binding */ zoomInDownOnEnterAnimation),
/* harmony export */   "zoomInLeftAnimation": () => (/* binding */ zoomInLeftAnimation),
/* harmony export */   "zoomInLeftOnEnterAnimation": () => (/* binding */ zoomInLeftOnEnterAnimation),
/* harmony export */   "zoomInOnEnterAnimation": () => (/* binding */ zoomInOnEnterAnimation),
/* harmony export */   "zoomInRightAnimation": () => (/* binding */ zoomInRightAnimation),
/* harmony export */   "zoomInRightOnEnterAnimation": () => (/* binding */ zoomInRightOnEnterAnimation),
/* harmony export */   "zoomInUpAnimation": () => (/* binding */ zoomInUpAnimation),
/* harmony export */   "zoomInUpOnEnterAnimation": () => (/* binding */ zoomInUpOnEnterAnimation),
/* harmony export */   "zoomOutAnimation": () => (/* binding */ zoomOutAnimation),
/* harmony export */   "zoomOutDownAnimation": () => (/* binding */ zoomOutDownAnimation),
/* harmony export */   "zoomOutDownOnLeaveAnimation": () => (/* binding */ zoomOutDownOnLeaveAnimation),
/* harmony export */   "zoomOutLeftAnimation": () => (/* binding */ zoomOutLeftAnimation),
/* harmony export */   "zoomOutLeftOnLeaveAnimation": () => (/* binding */ zoomOutLeftOnLeaveAnimation),
/* harmony export */   "zoomOutOnLeaveAnimation": () => (/* binding */ zoomOutOnLeaveAnimation),
/* harmony export */   "zoomOutRightAnimation": () => (/* binding */ zoomOutRightAnimation),
/* harmony export */   "zoomOutRightOnLeaveAnimation": () => (/* binding */ zoomOutRightOnLeaveAnimation),
/* harmony export */   "zoomOutUpAnimation": () => (/* binding */ zoomOutUpAnimation),
/* harmony export */   "zoomOutUpOnLeaveAnimation": () => (/* binding */ zoomOutUpOnLeaveAnimation)
/* harmony export */ });
/* harmony import */ var _angular_animations__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! @angular/animations */ 4851);

function useAnimationIncludingChildren(animation, options) {
  return [...(options && options.animateChildren === 'before' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : []), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.useAnimation)(animation), ...(!options || !options.animateChildren || options.animateChildren === 'together' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : [])]), ...(options && options.animateChildren === 'after' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : [])];
}
const bounce = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -30px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -30px, 0)',
  easing: 'cubic-bezier(0.755, 0.05, 0.855, 0.06)',
  offset: 0.43
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.755, 0.05, 0.855, 0.06)',
  offset: 0.53
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -15px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.7
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.755, 0.05, 0.855, 0.06)',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -4px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.9
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0 = bounce;
const DEFAULT_DURATION = 1000;
function bounceAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounce', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'center bottom'
  }), ...useAnimationIncludingChildren(bounce(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION
    }
  })]);
}
function bounceOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'center bottom'
  }), ...useAnimationIncludingChildren(bounce(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION
    }
  })]);
}
const flash = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  easing: 'ease',
  offset: 0.25
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  easing: 'ease',
  offset: 0.75
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$1 = flash;
const DEFAULT_DURATION$1 = 1000;
function flashAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flash', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [...useAnimationIncludingChildren(flash(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1
    }
  })]);
}
function flashOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flashOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(flash(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1
    }
  })]);
}
const headShake = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'translateX(0)',
  easing: 'ease-in-out',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translateX(-6px) rotateY(-9deg)',
  easing: 'ease-in-out',
  offset: 0.065
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translateX(5px) rotateY(7deg)',
  easing: 'ease-in-out',
  offset: 0.185
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translateX(-3px) rotateY(-5deg)',
  easing: 'ease-in-out',
  offset: 0.315
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translateX(2px) rotateY(3deg)',
  easing: 'ease-in-out',
  offset: 0.435
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translateX(0)',
  easing: 'ease-in-out',
  offset: 0.5
})]))]);
const ɵ0$2 = headShake;
const DEFAULT_DURATION$2 = 1000;
function headShakeAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'headShake', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [...useAnimationIncludingChildren(headShake(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$2
    }
  })]);
}
function headShakeOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'headShakeOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(headShake(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$2
    }
  })]);
}
const heartBeat = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'scale(1)',
  easing: 'ease-in-out',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale({{scale}})',
  easing: 'ease-in-out',
  offset: 0.14
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale(1)',
  easing: 'ease-in-out',
  offset: 0.28
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale({{scale}})',
  easing: 'ease-in-out',
  offset: 0.42
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale(1)',
  easing: 'ease-in-out',
  offset: 0.7
})]))]);
const ɵ0$3 = heartBeat;
const DEFAULT_DURATION$3 = 1300;
const DEFAULT_SCALE = 1.3;
function heartBeatAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'heartBeat', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [...useAnimationIncludingChildren(heartBeat(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$3,
      scale: options && options.scale || DEFAULT_SCALE
    }
  })]);
}
function heartBeatOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'heartBeatOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(heartBeat(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$3,
      scale: options && options.scale || DEFAULT_SCALE
    }
  })]);
}
const jello = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0.111
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'skewX(-12.5deg) skewY(-12.5deg)',
  easing: 'ease',
  offset: 0.222
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'skewX(6.25deg) skewY(6.25deg)',
  easing: 'ease',
  offset: 0.333
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'skewX(-3.125deg) skewY(-3.125deg)',
  easing: 'ease',
  offset: 0.444
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'skewX(1.5625deg) skewY(1.5625deg)',
  easing: 'ease',
  offset: 0.555
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'skewX(-0.78125deg) skewY(-0.78125deg)',
  easing: 'ease',
  offset: 0.666
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'skewX(0.390625deg) skewY(0.390625deg)',
  easing: 'ease',
  offset: 0.777
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'skewX(-0.1953125deg) skewY(-0.1953125deg)',
  easing: 'ease',
  offset: 0.888
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'skewX(0deg) skewY(0deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$4 = jello;
const DEFAULT_DURATION$4 = 1000;
function jelloAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'jello', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'center'
  }), ...useAnimationIncludingChildren(jello(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$4
    }
  })]);
}
function jelloOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'jelloOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'center'
  }), ...useAnimationIncludingChildren(jello(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$4
    }
  })]);
}
const pulse = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d({{scale}}, {{scale}}, {{scale}})',
  easing: 'ease',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$5 = pulse;
const DEFAULT_DURATION$5 = 1000;
function pulseAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'pulse', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [...useAnimationIncludingChildren(pulse(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$5,
      scale: options && options.scale || 1.05
    }
  })]);
}
function pulseOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'pulseOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(pulse(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$5,
      scale: options && options.scale || 1.05
    }
  })]);
}
const rubberBand = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.25, 0.75, 1)',
  easing: 'ease',
  offset: 0.3
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.75, 1.25, 1)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.15, 0.85, 1)',
  easing: 'ease',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.95, 1.05, 1)',
  easing: 'ease',
  offset: 0.65
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.05, 0.95, 1)',
  easing: 'ease',
  offset: 0.75
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$6 = rubberBand;
const DEFAULT_DURATION$6 = 1000;
function rubberBandAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rubberBand', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [...useAnimationIncludingChildren(rubberBand(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$6
    }
  })]);
}
function rubberBandOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rubberBandOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(rubberBand(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$6
    }
  })]);
}
const shake = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0.1
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0.3
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0.7
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0.9
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$7 = shake;
const DEFAULT_DURATION$7 = 1000;
function shakeAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'shake', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [...useAnimationIncludingChildren(shake(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$7,
      translate: options && options.translate || '10px'
    }
  })]);
}
function shakeOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'shakeOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(shake(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$7,
      translate: options && options.translate || '10px'
    }
  })]);
}
const swing = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'top center',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'rotate3d(0, 0, 1, 0deg)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'rotate3d(0, 0, 1, 15deg)',
  easing: 'ease',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'rotate3d(0, 0, 1, -10deg)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'rotate3d(0, 0, 1, 5deg)',
  easing: 'ease',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'rotate3d(0, 0, 1, -5deg)',
  easing: 'ease',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'rotate3d(0, 0, 1, 0deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$8 = swing;
const DEFAULT_DURATION$8 = 1000;
function swingAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'swing', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [...useAnimationIncludingChildren(swing(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$8
    }
  })]);
}
function swingOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'swingOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'top center'
  }), ...useAnimationIncludingChildren(swing(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$8
    }
  })]);
}
const tada = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.9, 0.9, 0.9) rotate3d(0, 0, 1, -3deg)',
  easing: 'ease',
  offset: 0.1
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.9, 0.9, 0.9) rotate3d(0, 0, 1, -3deg)',
  easing: 'ease',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1) rotate3d(0, 0, 1, 3deg)',
  easing: 'ease',
  offset: 0.3
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1) rotate3d(0, 0, 1, -3deg)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1) rotate3d(0, 0, 1, 3deg)',
  easing: 'ease',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1) rotate3d(0, 0, 1, -3deg)',
  easing: 'ease',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1) rotate3d(0, 0, 1, 3deg)',
  easing: 'ease',
  offset: 0.7
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1) rotate3d(0, 0, 1, -3deg)',
  easing: 'ease',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1) rotate3d(0, 0, 1, 3deg)',
  easing: 'ease',
  offset: 0.9
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$9 = tada;
const DEFAULT_DURATION$9 = 1000;
function tadaAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'tada', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [...useAnimationIncludingChildren(tada(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$9
    }
  })]);
}
function tadaOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'tadaOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(tada(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$9
    }
  })]);
}
const wobble = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-25%, 0, 0) rotate3d(0, 0, 1, -5deg)',
  easing: 'ease',
  offset: 0.15
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(20%, 0, 0) rotate3d(0, 0, 1, 3deg)',
  easing: 'ease',
  offset: 0.3
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-15%, 0, 0) rotate3d(0, 0, 1, -3deg)',
  easing: 'ease',
  offset: 0.45
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(10%, 0, 0) rotate3d(0, 0, 1, 2deg)',
  easing: 'ease',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-5%, 0, 0) rotate3d(0, 0, 1, -1deg)',
  easing: 'ease',
  offset: 0.75
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$a = wobble;
const DEFAULT_DURATION$a = 1000;
function wobbleAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'wobble', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(`0 ${options && options.direction || '<=>'} 1`, [...useAnimationIncludingChildren(wobble(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$a
    }
  })]);
}
function wobbleOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'wobbleOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(wobble(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$a
    }
  })]);
}
const bounceInDown = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -{{translate}}, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 25px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -10px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.75
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 5px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.9
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})]))]));
const ɵ0$b = bounceInDown;
const DEFAULT_DURATION$b = 1000;
function bounceInDownAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceInDown', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceInDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$b,
      translate: options && options.translate || '3000px'
    }
  })]);
}
function bounceInDownOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceInDownOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceInDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$b,
      translate: options && options.translate || '3000px'
    }
  })]);
}
const bounceInLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(25px, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-10px, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.75
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(5px, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.9
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})]))]));
const ɵ0$c = bounceInLeft;
const DEFAULT_DURATION$c = 1000;
function bounceInLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceInLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceInLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$c,
      translate: options && options.translate || '3000px'
    }
  })]);
}
function bounceInLeftOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceInLeftOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceInLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$c,
      translate: options && options.translate || '3000px'
    }
  })]);
}
const bounceInRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-25px, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(10px, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.75
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-5px, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.9
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})]))]));
const ɵ0$d = bounceInRight;
const DEFAULT_DURATION$d = 1000;
function bounceInRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceInRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceInRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$d,
      translate: options && options.translate || '3000px'
    }
  })]);
}
function bounceInRightOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceInRightOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceInRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$d,
      translate: options && options.translate || '3000px'
    }
  })]);
}
const bounceInUp = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, {{translate}}, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -20px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 10px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.75
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -5px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.9
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -5px, 0)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})]))]));
const ɵ0$e = bounceInUp;
const DEFAULT_DURATION$e = 1000;
function bounceInUpAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceInUp', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceInUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$e,
      translate: options && options.translate || '3000px'
    }
  })]);
}
function bounceInUpOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceInUpOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceInUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$e,
      translate: options && options.translate || '3000px'
    }
  })]);
}
const bounceIn = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.3, 0.3, 0.3)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.9, 0.9, 0.9)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.03, 1.03, 1.03)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.97, 0.97, 0.97)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1, 1, 1)',
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'cubic-bezier(0.215, 0.61, 0.355, 1)',
  offset: 1
})]))]));
const ɵ0$f = bounceIn;
const DEFAULT_DURATION$f = 750;
function bounceInAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceIn', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$f
    }
  })]);
}
function bounceInOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceInOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(bounceIn(), options)]), {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$f
    }
  })]);
}
const bounceOutDown = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 10px, 0)',
  easing: 'ease',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -20px, 0)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -20px, 0)',
  easing: 'ease',
  offset: 0.45
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, {{translate}}, 0)',
  easing: 'ease',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0.45
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  easing: 'ease',
  offset: 1
})]))]));
const ɵ0$g = bounceOutDown;
const DEFAULT_DURATION$g = 1000;
function bounceOutDownAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOutDown', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(bounceOutDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$g,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function bounceOutDownOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOutDownOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(bounceOutDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$g,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const bounceOutLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(20px, 0, 0)',
  easing: 'ease',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$h = bounceOutLeft;
const DEFAULT_DURATION$h = 1000;
function bounceOutLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOutLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(bounceOutLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$h,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function bounceOutLeftOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOutLeftOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(bounceOutLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$h,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const bounceOutRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(-20px, 0, 0)',
  easing: 'ease',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$i = bounceOutRight;
const DEFAULT_DURATION$i = 1000;
function bounceOutRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOutRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(bounceOutRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$i,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function bounceOutRightOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOutRightOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(bounceOutRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$i,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const bounceOutUp = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -10px, 0)',
  easing: 'ease',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 20px, 0)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 20px, 0)',
  easing: 'ease',
  offset: 0.45
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -{{translate}}, 0)',
  easing: 'ease',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0.45
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  easing: 'ease',
  offset: 1
})]))])]));
const ɵ0$j = bounceOutUp;
const DEFAULT_DURATION$j = 1000;
function bounceOutUpAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOutUp', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(bounceOutUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$j,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function bounceOutUpOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOutUpOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(bounceOutUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$j,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const bounceOut = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.9, 0.9, 0.9)',
  easing: 'ease',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1)',
  easing: 'ease',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1.1, 1.1, 1.1)',
  easing: 'ease',
  offset: 0.55
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.3, 0.3, 0.3)',
  easing: 'ease',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0.55
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  easing: 'ease',
  offset: 1
})]))]));
const ɵ0$k = bounceOut;
const DEFAULT_DURATION$k = 750;
function bounceOutAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOut', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(bounceOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$k
    }
  })]);
}
function bounceOutOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'bounceOutOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(bounceOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$k
    }
  })]);
}
const fadeInDownBig = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d(0, -{{translate}}, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$l = fadeInDownBig;
const DEFAULT_DURATION$l = 1000;
function fadeInDownBigAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInDownBig', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInDownBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$l,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function fadeInDownBigOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInDownBigOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInDownBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$l,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const fadeInDown = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d(0, -{{translate}}, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$m = fadeInDown;
const DEFAULT_DURATION$m = 1000;
function fadeInDownAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInDown', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$m,
      translate: options && options.translate || '100%'
    }
  })]);
}
function fadeInDownOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInDownOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$m,
      translate: options && options.translate || '100%'
    }
  })]);
}
const fadeInLeftBig = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$n = fadeInLeftBig;
const DEFAULT_DURATION$n = 1000;
function fadeInLeftBigAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInLeftBig', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInLeftBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$n,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function fadeInLeftBigOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInLeftBigOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInLeftBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$n,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const fadeInLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$o = fadeInLeft;
const DEFAULT_DURATION$o = 1000;
function fadeInLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$o,
      translate: options && options.translate || '100%'
    }
  })]);
}
function fadeInLeftOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInLeftOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$o,
      translate: options && options.translate || '100%'
    }
  })]);
}
const fadeInRightBig = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$p = fadeInRightBig;
const DEFAULT_DURATION$p = 1000;
function fadeInRightBigAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInRightBig', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInRightBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$p,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function fadeInRightBigOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInRightBigOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInRightBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$p,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const fadeInRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$q = fadeInRight;
const DEFAULT_DURATION$q = 1000;
function fadeInRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$q,
      translate: options && options.translate || '100%'
    }
  })]);
}
function fadeInRightOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInRightOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$q,
      translate: options && options.translate || '100%'
    }
  })]);
}
const fadeInUpBig = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d(0, {{translate}}, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$r = fadeInUpBig;
const DEFAULT_DURATION$r = 1000;
function fadeInUpBigAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInUpBig', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInUpBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$r,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function fadeInUpBigOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInUpBigOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInUpBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$r,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const fadeInUp = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d(0, {{translate}}, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$s = fadeInUp;
const DEFAULT_DURATION$s = 1000;
function fadeInUpAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInUp', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$s,
      translate: options && options.translate || '100%'
    }
  })]);
}
function fadeInUpOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInUpOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$s,
      translate: options && options.translate || '100%'
    }
  })]);
}
const fadeIn = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$t = fadeIn;
const DEFAULT_DURATION$t = 1000;
function fadeInAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeIn', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$t
    }
  })]);
}
function fadeInOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$t
    }
  })]);
}
const fadeOutDownBig = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d(0, {{translate}}, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$u = fadeOutDownBig;
const DEFAULT_DURATION$u = 1000;
function fadeOutDownBigAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutDownBig', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(fadeOutDownBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$u,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function fadeOutDownBigOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutDownBigOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutDownBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$u,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const fadeOutDown = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d(0, {{translate}}, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$v = fadeOutDown;
const DEFAULT_DURATION$v = 1000;
function fadeOutDownAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutDown', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(fadeOutDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$v,
      translate: options && options.translate || '100%'
    }
  })]);
}
function fadeOutDownOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutDownOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$v,
      translate: options && options.translate || '100%'
    }
  })]);
}
const fadeOutLeftBig = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$w = fadeOutLeftBig;
const DEFAULT_DURATION$w = 1000;
function fadeOutLeftBigAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutLeftBig', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(fadeOutLeftBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$w,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function fadeOutLeftBigOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutLeftBigOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutLeftBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$w,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const fadeOutLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$x = fadeOutLeft;
const DEFAULT_DURATION$x = 1000;
function fadeOutLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(fadeOutLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$x,
      translate: options && options.translate || '100%'
    }
  })]);
}
function fadeOutLeftOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutLeftOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$x,
      translate: options && options.translate || '100%'
    }
  })]);
}
const fadeOutRightBig = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$y = fadeOutRightBig;
const DEFAULT_DURATION$y = 1000;
function fadeOutRightBigAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutRightBig', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(fadeOutRightBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$y,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function fadeOutRightBigOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutRightBigOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutRightBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$y,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const fadeOutRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$z = fadeOutRight;
const DEFAULT_DURATION$z = 1000;
function fadeOutRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(fadeOutRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$z,
      translate: options && options.translate || '100%'
    }
  })]);
}
function fadeOutRightOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutRightOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$z,
      translate: options && options.translate || '100%'
    }
  })]);
}
const fadeOutUpBig = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d(0, -{{translate}}, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$A = fadeOutUpBig;
const DEFAULT_DURATION$A = 1000;
function fadeOutUpBigAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutUpBig', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(fadeOutUpBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$A,
      translate: options && options.translate || '2000px'
    }
  })]);
}
function fadeOutUpBigOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutUpBigOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutUpBig(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$A,
      translate: options && options.translate || '2000px'
    }
  })]);
}
const fadeOutUp = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d(0, -{{translate}}, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$B = fadeOutUp;
const DEFAULT_DURATION$B = 1000;
function fadeOutUpAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutUp', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(fadeOutUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$B,
      translate: options && options.translate || '100%'
    }
  })]);
}
function fadeOutUpOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutUpOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$B,
      translate: options && options.translate || '100%'
    }
  })]);
}
const fadeOut = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$C = fadeOut;
const DEFAULT_DURATION$C = 1000;
function fadeOutAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOut', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(fadeOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$C
    }
  })]);
}
function fadeOutOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$C
    }
  })]);
}
const flipInX = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  transform: 'perspective(400px) rotate3d(1, 0, 0, {{degrees}}deg)',
  opacity: 0,
  easing: 'ease-in',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(1, 0, 0, -20deg)',
  opacity: 0.5,
  easing: 'ease-in',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(1, 0, 0, 10deg)',
  opacity: 1,
  easing: 'ease-in',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(1, 0, 0, -5deg)',
  easing: 'ease',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$D = flipInX;
const DEFAULT_DURATION$D = 1000;
function flipInXAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flipInX', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flipInX(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$D,
      degrees: options && options.degrees || 90
    }
  })]);
}
function flipInXOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flipInXOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flipInX(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$D,
      degrees: options && options.degrees || 90
    }
  })]);
}
const flipInY = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  transform: 'perspective(400px) rotate3d(0, 1, 0, {{degrees}}deg)',
  opacity: 0,
  easing: 'ease-in',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(0, 1, 0, -20deg)',
  opacity: 0.5,
  easing: 'ease-in',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(0, 1, 0, 10deg)',
  opacity: 1,
  easing: 'ease-in',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(0, 1, 0, -5deg)',
  easing: 'ease',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$E = flipInY;
const DEFAULT_DURATION$E = 1000;
function flipInYAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flipInY', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flipInY(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$E,
      degrees: options && options.degrees || 90
    }
  })]);
}
function flipInYOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flipInYOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flipInY(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$E,
      degrees: options && options.degrees || 90
    }
  })]);
}
const flipOutX = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px)',
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(1, 0, 0, -20deg)',
  opacity: 1,
  easing: 'ease',
  offset: 0.3
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(1, 0, 0, {{degrees}}deg)',
  opacity: 0,
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$F = flipOutX;
const DEFAULT_DURATION$F = 750;
function flipOutXAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flipOutX', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flipOutX(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$F,
      degrees: options && options.degrees || 90
    }
  })]);
}
function flipOutXOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flipOutXOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flipOutX(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$F,
      degrees: options && options.degrees || 90
    }
  })]);
}
const flipOutY = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px)',
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(0, 1, 0, -15deg)',
  opacity: 1,
  easing: 'ease',
  offset: 0.3
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) rotate3d(0, 1, 0, {{degrees}}deg)',
  opacity: 0,
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$G = flipOutY;
const DEFAULT_DURATION$G = 750;
function flipOutYAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flipOutY', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flipOutY(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$G,
      degrees: options && options.degrees || 90
    }
  })]);
}
function flipOutYOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flipOutYOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flipOutY(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$G,
      degrees: options && options.degrees || 90
    }
  })]);
}
const flip = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) scale3d(1, 1, 1) translate3d(0, 0, 0) rotate3d(0, 1, 0, -360deg)',
  easing: 'ease-out',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) scale3d(1, 1, 1) translate3d(0, 0, 150px) rotate3d(0, 1, 0, -190deg)',
  easing: 'ease-out',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) scale3d(1, 1, 1) translate3d(0, 0, 150px) rotate3d(0, 1, 0, -170deg)',
  easing: 'ease-out',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) scale3d(0.95, 0.95, 0.95) translate3d(0, 0, 0) rotate3d(0, 1, 0, 0deg)',
  easing: 'ease-in',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'perspective(400px) scale3d(1, 1, 1) translate3d(0, 0, 0) rotate3d(0, 1, 0, 0deg)',
  easing: 'ease-in',
  offset: 1
})]))]);
const ɵ0$H = flip;
const DEFAULT_DURATION$H = 1000;
function flipAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flip', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 <=> 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flip(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$H
    }
  })]);
}
function flipOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'flipOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'backface-visibility': 'visible'
  }), ...useAnimationIncludingChildren(flip(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$H
    }
  })]);
}
const lightSpeedIn = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d({{translate}}, 0, 0) skewX(-30deg)',
  easing: 'ease-out',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'skewX(20deg)',
  easing: 'ease-out',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'skewX(-5deg)',
  easing: 'ease-out',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease-out',
  offset: 1
})]))]);
const ɵ0$I = lightSpeedIn;
const DEFAULT_DURATION$I = 1000;
function lightSpeedInAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'lightSpeedIn', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(lightSpeedIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$I,
      translate: options && options.translate || '100%'
    }
  })]);
}
function lightSpeedInOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'lightSpeedInOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(lightSpeedIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$I,
      translate: options && options.translate || '100%'
    }
  })]);
}
const lightSpeedOut = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease-in',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d({{translate}}, 0, 0) skewX(30deg)',
  easing: 'ease-in',
  offset: 1
})]))]);
const ɵ0$J = lightSpeedOut;
const DEFAULT_DURATION$J = 1000;
function lightSpeedOutAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'lightSpeedOut', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(lightSpeedOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$J,
      translate: options && options.translate || '100%'
    }
  })]);
}
function lightSpeedOutOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'lightSpeedOutOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(lightSpeedOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$J,
      translate: options && options.translate || '100%'
    }
  })]);
}
const rotateInDownLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'rotate3d(0, 0, 1, 0deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$K = rotateInDownLeft;
const DEFAULT_DURATION$K = 1000;
function rotateInDownLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateInDownLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'left bottom'
  }), ...useAnimationIncludingChildren(rotateInDownLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$K,
      degrees: options && options.degrees || -45
    }
  })]);
}
function rotateInDownLeftOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateInDownLeftOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'left bottom'
  }), ...useAnimationIncludingChildren(rotateInDownLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$K,
      degrees: options && options.degrees || -45
    }
  })]);
}
const rotateInDownRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'rotate3d(0, 0, 1, 0deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$L = rotateInDownRight;
const DEFAULT_DURATION$L = 1000;
function rotateInDownRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateInDownRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'right bottom'
  }), ...useAnimationIncludingChildren(rotateInDownRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$L,
      degrees: options && options.degrees || 45
    }
  })]);
}
function rotateInDownRightOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateInDownRightOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'right bottom'
  }), ...useAnimationIncludingChildren(rotateInDownRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$L,
      degrees: options && options.degrees || 45
    }
  })]);
}
const rotateInUpLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'rotate3d(0, 0, 1, 0deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$M = rotateInUpLeft;
const DEFAULT_DURATION$M = 1000;
function rotateInUpLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateInUpLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'left bottom'
  }), ...useAnimationIncludingChildren(rotateInUpLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$M,
      degrees: options && options.degrees || 45
    }
  })]);
}
function rotateInUpLeftOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateInUpLeftOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'left bottom'
  }), ...useAnimationIncludingChildren(rotateInUpLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$M,
      degrees: options && options.degrees || 45
    }
  })]);
}
const rotateInUpRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'rotate3d(0, 0, 1, 0deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$N = rotateInUpRight;
const DEFAULT_DURATION$N = 1000;
function rotateInUpRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateInUpRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'right bottom'
  }), ...useAnimationIncludingChildren(rotateInUpRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$N,
      degrees: options && options.degrees || -90
    }
  })]);
}
function rotateInUpRightOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateInUpRightOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'right bottom'
  }), ...useAnimationIncludingChildren(rotateInUpRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$N,
      degrees: options && options.degrees || -90
    }
  })]);
}
const rotateIn = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'rotate({{degrees}}deg)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'rotate(0deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$O = rotateIn;
const DEFAULT_DURATION$O = 1000;
function rotateInAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateIn', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'center'
  }), ...useAnimationIncludingChildren(rotateIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$O,
      degrees: options && options.degrees || -200
    }
  })]);
}
function rotateInOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateInOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'center'
  }), ...useAnimationIncludingChildren(rotateIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$O,
      degrees: options && options.degrees || -200
    }
  })]);
}
const rotateOutDownLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$P = rotateOutDownLeft;
const DEFAULT_DURATION$P = 1000;
function rotateOutDownLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOutDownLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'left bottom'
  }), ...useAnimationIncludingChildren(rotateOutDownLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$P,
      degrees: options && options.degrees || 45
    }
  })]);
}
function rotateOutDownLeftOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOutDownLeftOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'left bottom'
  }), ...useAnimationIncludingChildren(rotateOutDownLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$P,
      degrees: options && options.degrees || 45
    }
  })]);
}
const rotateOutDownRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$Q = rotateOutDownRight;
const DEFAULT_DURATION$Q = 1000;
function rotateOutDownRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOutDownRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'right bottom'
  }), ...useAnimationIncludingChildren(rotateOutDownRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$Q,
      degrees: options && options.degrees || -45
    }
  })]);
}
function rotateOutDownRightOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOutDownRightOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'right bottom'
  }), ...useAnimationIncludingChildren(rotateOutDownRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$Q,
      degrees: options && options.degrees || -45
    }
  })]);
}
const rotateOutUpLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$R = rotateOutUpLeft;
const DEFAULT_DURATION$R = 1000;
function rotateOutUpLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOutUpLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'left bottom'
  }), ...useAnimationIncludingChildren(rotateOutUpLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$R,
      degrees: options && options.degrees || -45
    }
  })]);
}
function rotateOutUpLeftOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOutUpLeftOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'left bottom'
  }), ...useAnimationIncludingChildren(rotateOutUpLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$R,
      degrees: options && options.degrees || -45
    }
  })]);
}
const rotateOutUpRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$S = rotateOutUpRight;
const DEFAULT_DURATION$S = 1000;
function rotateOutUpRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOutUpRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'right bottom'
  }), ...useAnimationIncludingChildren(rotateOutUpRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$S,
      degrees: options && options.degrees || 90
    }
  })]);
}
function rotateOutUpRightOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOutUpRightOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'right bottom'
  }), ...useAnimationIncludingChildren(rotateOutUpRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$S,
      degrees: options && options.degrees || 90
    }
  })]);
}
const rotateOut = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'rotate({{degrees}}deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$T = rotateOut;
const DEFAULT_DURATION$T = 1000;
function rotateOutAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOut', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'center'
  }), ...useAnimationIncludingChildren(rotateOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$T,
      degrees: options && options.degrees || 200
    }
  })]);
}
function rotateOutOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotateOutOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    'transform-origin': 'center'
  }), ...useAnimationIncludingChildren(rotateOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$T,
      degrees: options && options.degrees || 200
    }
  })]);
}
const slideInDown = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  transform: 'translate3d(0, -{{translate}}, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$U = slideInDown;
const DEFAULT_DURATION$U = 1000;
function slideInDownAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideInDown', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(slideInDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$U,
      translate: options && options.translate || '100%'
    }
  })]);
}
function slideInDownOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideInDownOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(slideInDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$U,
      translate: options && options.translate || '100%'
    }
  })]);
}
const slideInLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  transform: 'translate3d(-{{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$V = slideInLeft;
const DEFAULT_DURATION$V = 1000;
function slideInLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideInLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(slideInLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$V,
      translate: options && options.translate || '100%'
    }
  })]);
}
function slideInLeftOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideInLeftOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(slideInLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$V,
      translate: options && options.translate || '100%'
    }
  })]);
}
const slideInRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  transform: 'translate3d({{translate}}, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$W = slideInRight;
const DEFAULT_DURATION$W = 1000;
function slideInRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideInRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(slideInRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$W,
      translate: options && options.translate || '100%'
    }
  })]);
}
function slideInRightOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideInRightOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(slideInRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$W,
      translate: options && options.translate || '100%'
    }
  })]);
}
const slideInUp = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  transform: 'translate3d(0, {{translate}}, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$X = slideInUp;
const DEFAULT_DURATION$X = 1000;
function slideInUpAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideInUp', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(slideInUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$X,
      translate: options && options.translate || '100%'
    }
  })]);
}
function slideInUpOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideInUpOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(slideInUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$X,
      translate: options && options.translate || '100%'
    }
  })]);
}
const slideOutDown = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, {{translate}}, 0)',
  visibility: 'hidden',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$Y = slideOutDown;
const DEFAULT_DURATION$Y = 1000;
function slideOutDownAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideOutDown', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(slideOutDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$Y,
      translate: options && options.translate || '100%'
    }
  })]);
}
function slideOutDownOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideOutDownOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(slideOutDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$Y,
      translate: options && options.translate || '100%'
    }
  })]);
}
const slideOutLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(-{{translate}}, 0, 0)',
  visibility: 'hidden',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$Z = slideOutLeft;
const DEFAULT_DURATION$Z = 1000;
function slideOutLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideOutLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(slideOutLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$Z,
      translate: options && options.translate || '100%'
    }
  })]);
}
function slideOutLeftOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideOutLeftOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(slideOutLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$Z,
      translate: options && options.translate || '100%'
    }
  })]);
}
const slideOutRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d({{translate}}, 0, 0)',
  visibility: 'hidden',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$_ = slideOutRight;
const DEFAULT_DURATION$_ = 1000;
function slideOutRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideOutRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(slideOutRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$_,
      translate: options && options.translate || '100%'
    }
  })]);
}
function slideOutRightOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideOutRightOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(slideOutRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$_,
      translate: options && options.translate || '100%'
    }
  })]);
}
const slideOutUp = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'translate3d(0, -{{translate}}, 0)',
  visibility: 'hidden',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$$ = slideOutUp;
const DEFAULT_DURATION$$ = 1000;
function slideOutUpAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideOutUp', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(slideOutUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$$,
      translate: options && options.translate || '100%'
    }
  })]);
}
function slideOutUpOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'slideOutUpOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(slideOutUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$$,
      translate: options && options.translate || '100%'
    }
  })]);
}
const zoomInDown = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'scale3d(0.1, 0.1, 0.1) translate3d(0, -1000px, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(0.475, 0.475, 0.475) translate3d(0, 60px, 0)',
  easing: 'cubic-bezier(0.55, 0.055, 0.675, 0.19)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(1, 1, 1) translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.175, 0.885, 0.32, 1)',
  offset: 1
})]))]);
const ɵ0$10 = zoomInDown;
const DEFAULT_DURATION$10 = 1000;
function zoomInDownAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomInDown', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomInDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$10
    }
  })]);
}
function zoomInDownOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomInDownOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomInDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$10
    }
  })]);
}
const zoomInLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'scale3d(0.1, 0.1, 0.1) translate3d(-3000px, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(0.475, 0.475, 0.475) translate3d(10px, 0, 0)',
  easing: 'cubic-bezier(0.55, 0.055, 0.675, 0.19)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(1, 1, 1) translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.175, 0.885, 0.32, 1)',
  offset: 1
})]))]);
const ɵ0$11 = zoomInLeft;
const DEFAULT_DURATION$11 = 1000;
function zoomInLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomInLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomInLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$11
    }
  })]);
}
function zoomInLeftOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomInLeftOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomInLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$11
    }
  })]);
}
const zoomInRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'scale3d(0.1, 0.1, 0.1) translate3d(1000px, 0, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(0.475, 0.475, 0.475) translate3d(-10px, 0, 0)',
  easing: 'cubic-bezier(0.55, 0.055, 0.675, 0.19)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(1, 1, 1) translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.175, 0.885, 0.32, 1)',
  offset: 1
})]))]);
const ɵ0$12 = zoomInRight;
const DEFAULT_DURATION$12 = 1000;
function zoomInRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomInRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomInRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$12
    }
  })]);
}
function zoomInRightOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomInRightOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomInRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$12
    }
  })]);
}
const zoomInUp = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'scale3d(0.1, 0.1, 0.1) translate3d(0, 1000px, 0)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(0.475, 0.475, 0.475) translate3d(0, -60px, 0)',
  easing: 'cubic-bezier(0.55, 0.055, 0.675, 0.19)',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(1, 1, 1) translate3d(0, 0, 0)',
  easing: 'cubic-bezier(0.175, 0.885, 0.32, 1)',
  offset: 1
})]))]);
const ɵ0$13 = zoomInUp;
const DEFAULT_DURATION$13 = 1000;
function zoomInUpAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomInUp', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomInUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$13
    }
  })]);
}
function zoomInUpOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomInUpOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomInUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$13
    }
  })]);
}
const zoomIn = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  easing: 'ease',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  transform: 'scale3d(0.3, 0.3, 0.3)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 1
})]))]));
const ɵ0$14 = zoomIn;
const DEFAULT_DURATION$14 = 1000;
function zoomInAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomIn', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$14
    }
  })]);
}
function zoomInOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomInOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(zoomIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$14
    }
  })]);
}
const zoomOutDown = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center bottom',
  opacity: 1,
  transform: 'scale3d(0.475, 0.475, 0.475) translate3d(0, -60px, 0)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center bottom',
  opacity: 0,
  transform: 'scale3d(0.1, 0.1, 0.1) translate3d(0, 2000px, 0)',
  easing: 'cubic-bezier(0.55, 0.055, 0.675, 0.19)',
  offset: 1
})]))]);
const ɵ0$15 = zoomOutDown;
const DEFAULT_DURATION$15 = 1000;
function zoomOutDownAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOutDown', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(zoomOutDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$15
    }
  })]);
}
function zoomOutDownOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOutDownOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(zoomOutDown(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$15
    }
  })]);
}
const zoomOutLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(0.475, 0.475, 0.475) translate3d(42px, 0, 0)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'scale3d(0.1, 0.1, 0.1) translate3d(-2000px, 0, 0)',
  easing: 'ease',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center center',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'left center',
  offset: 0.4
})]))]));
const ɵ0$16 = zoomOutLeft;
const DEFAULT_DURATION$16 = 1000;
function zoomOutLeftAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOutLeft', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(zoomOutLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$16
    }
  })]);
}
function zoomOutLeftOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOutLeftOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(zoomOutLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$16
    }
  })]);
}
const zoomOutRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(0.475, 0.475, 0.475) translate3d(-42px, 0, 0)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'scale3d(0.1, 0.1, 0.1) translate3d(2000px, 0, 0)',
  easing: 'ease',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center center',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'right center',
  offset: 0.4
})]))]));
const ɵ0$17 = zoomOutRight;
const DEFAULT_DURATION$17 = 1000;
function zoomOutRightAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOutRight', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(zoomOutRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$17
    }
  })]);
}
function zoomOutRightOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOutRightOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(zoomOutRight(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$17
    }
  })]);
}
const zoomOutUp = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center bottom',
  opacity: 1,
  transform: 'scale3d(0.475, 0.475, 0.475) translate3d(0, 60px, 0)',
  easing: 'ease',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center bottom',
  opacity: 0,
  transform: 'scale3d(0.1, 0.1, 0.1) translate3d(0, -2000px, 0)',
  easing: 'cubic-bezier(0.55, 0.055, 0.675, 0.19)',
  offset: 1
})]))]);
const ɵ0$18 = zoomOutUp;
const DEFAULT_DURATION$18 = 1000;
function zoomOutUpAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOutUp', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(zoomOutUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$18
    }
  })]);
}
function zoomOutUpOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOutUpOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(zoomOutUp(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$18
    }
  })]);
}
const zoomOut = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'scale3d(0.3, 0.3, 0.3)',
  easing: 'ease',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  easing: 'ease',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(1, 1, 1)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  transform: 'scale3d(0.3, 0.3, 0.3)',
  easing: 'ease',
  offset: 0.5
})]))]));
const ɵ0$19 = zoomOut;
const DEFAULT_DURATION$19 = 1000;
function zoomOutAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOut', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(zoomOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$19
    }
  })]);
}
function zoomOutOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'zoomOutOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(zoomOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$19
    }
  })]);
}
const hinge = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  'transform-origin': 'top left',
  transform: 'translate3d(0, 0, 0)',
  easing: 'ease-in-out',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  'transform-origin': 'top left',
  transform: 'rotate3d(0, 0, 1, 80deg)',
  easing: 'ease-in-out',
  offset: 0.2
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  'transform-origin': 'top left',
  transform: 'rotate3d(0, 0, 1, 60deg)',
  easing: 'ease-in-out',
  offset: 0.4
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  'transform-origin': 'top left',
  transform: 'rotate3d(0, 0, 1, 80deg)',
  easing: 'ease-in-out',
  offset: 0.6
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  'transform-origin': 'top left',
  transform: 'rotate3d(0, 0, 1, 60deg)',
  easing: 'ease-in-out',
  offset: 0.8
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  'transform-origin': 'top left',
  transform: 'translate3d(0, 700px, 0)',
  easing: 'ease-in-out',
  offset: 1
})]))]);
const ɵ0$1a = hinge;
const DEFAULT_DURATION$1a = 2000;
function hingeAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'hinge', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(hinge(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1a
    }
  })]);
}
function hingeOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'hingeOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(hinge(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1a
    }
  })]);
}
const jackInTheBox = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center bottom',
  transform: 'scale(0.1) rotate(30deg)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center bottom',
  transform: 'rotate(-10deg)',
  easing: 'ease',
  offset: 0.5
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center bottom',
  transform: 'rotate(3deg)',
  easing: 'ease',
  offset: 0.7
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  'transform-origin': 'center bottom',
  transform: 'scale(1)',
  easing: 'ease',
  offset: 1
})])), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  offset: 1
})]))]));
const ɵ0$1b = jackInTheBox;
const DEFAULT_DURATION$1b = 1000;
function jackInTheBoxAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'jackInTheBox', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(jackInTheBox(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1b
    }
  })]);
}
function jackInTheBoxOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'jackInTheBoxOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(jackInTheBox(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1b
    }
  })]);
}
const rollIn = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  visibility: 'visible',
  opacity: 0,
  transform: 'translate3d({{translate}}, 0, 0) rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0) rotate3d(0, 0, 1, 0deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$1c = rollIn;
const DEFAULT_DURATION$1c = 1000;
function rollInAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rollIn', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(rollIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1c,
      degrees: options && options.degrees || -120,
      translate: options && options.translate || '-100%'
    }
  })]);
}
function rollInOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rollInOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(rollIn(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1c,
      degrees: options && options.degrees || -120,
      translate: options && options.translate || '-100%'
    }
  })]);
}
const rollOut = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 1,
  transform: 'translate3d(0, 0, 0) rotate3d(0, 0, 1, 0deg)',
  easing: 'ease',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  opacity: 0,
  transform: 'translate3d({{translate}}, 0, 0) rotate3d(0, 0, 1, {{degrees}}deg)',
  easing: 'ease',
  offset: 1
})]))]);
const ɵ0$1d = rollOut;
const DEFAULT_DURATION$1d = 1000;
function rollOutAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rollOut', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...useAnimationIncludingChildren(rollOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1d,
      degrees: options && options.degrees || 120,
      translate: options && options.translate || '100%'
    }
  })]);
}
function rollOutOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rollOutOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(rollOut(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1d,
      degrees: options && options.degrees || 120,
      translate: options && options.translate || '100%'
    }
  })]);
}
function animateChildrenOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'animateChildrenOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })])]);
}
function animateIncludingChildren(easing, options) {
  return [...(options && options.animateChildren === 'before' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : []), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}' + 'ms ' + '{{delay}}' + 'ms ' + easing)]), ...(!options || !options.animateChildren || options.animateChildren === 'together' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : [])]), ...(options && options.animateChildren === 'after' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : [])];
}
const DEFAULT_DURATION$1e = 200;
function collapseAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'collapse', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.state)('1', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    height: '0',
    visibility: 'hidden',
    overflow: 'hidden'
  })), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.state)('0', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    height: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
    visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
    overflow: 'hidden'
  })), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...animateIncludingChildren('ease-in', options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('1 => 0', [...animateIncludingChildren('ease-out', options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
function collapseHorizontallyAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'collapseHorizontally', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.state)('1', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    width: '0',
    visibility: 'hidden',
    overflow: 'hidden'
  })), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.state)('0', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    width: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
    visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
    overflow: 'hidden'
  })), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...animateIncludingChildren('ease-in', options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('1 => 0', [...animateIncludingChildren('ease-out', options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
const expand = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  height: '0',
  visibility: 'hidden',
  overflow: 'hidden',
  easing: 'ease-out',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  height: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  overflow: 'hidden',
  easing: 'ease-out',
  offset: 1
})])));
const ɵ0$1e = expand;
const expandRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  width: '0',
  visibility: 'hidden',
  overflow: 'hidden',
  easing: 'ease-out',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  width: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  overflow: 'hidden',
  easing: 'ease-out',
  offset: 1
})])));
const ɵ1 = expandRight;
const fadeInExpand = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  height: '0',
  opacity: 0,
  visibility: 'hidden',
  overflow: 'hidden',
  easing: 'ease-out',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  height: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  opacity: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  overflow: 'hidden',
  easing: 'ease-out',
  offset: 1
})])));
const ɵ2 = fadeInExpand;
const fadeInExpandRight = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  width: '0',
  opacity: 0,
  visibility: 'hidden',
  overflow: 'hidden',
  easing: 'ease-out',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  width: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  opacity: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  overflow: 'hidden',
  easing: 'ease-out',
  offset: 1
})])));
const ɵ3 = fadeInExpandRight;
const collapse = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  height: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  overflow: 'hidden',
  easing: 'ease-in',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  height: '0',
  visibility: 'hidden',
  overflow: 'hidden',
  easing: 'ease-in',
  offset: 1
})])));
const ɵ4 = collapse;
const collapseLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  width: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  overflow: 'hidden',
  easing: 'ease-in',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  width: '0',
  visibility: 'hidden',
  overflow: 'hidden',
  easing: 'ease-in',
  offset: 1
})])));
const ɵ5 = collapseLeft;
const fadeOutCollapse = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  height: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  opacity: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  overflow: 'hidden',
  easing: 'ease-in',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  height: '0',
  opacity: 0,
  visibility: 'hidden',
  overflow: 'hidden',
  easing: 'ease-in',
  offset: 1
})])));
const ɵ6 = fadeOutCollapse;
const fadeOutCollapseLeft = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)((0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  width: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  opacity: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  visibility: _angular_animations__WEBPACK_IMPORTED_MODULE_0__.AUTO_STYLE,
  overflow: 'hidden',
  easing: 'ease-in',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  width: '0',
  opacity: 0,
  visibility: 'hidden',
  overflow: 'hidden',
  easing: 'ease-in',
  offset: 1
})])));
const ɵ7 = fadeOutCollapseLeft;
function expandOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'expandOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(expand(), options)]), {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
function expandRightOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'expandRightOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(expandRight(), options)]), {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
function collapseOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'collapseOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(collapse(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
function collapseLeftOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'collapseLeftOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(collapseLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
function fadeInExpandOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInExpandOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInExpand(), options)]), {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
function fadeInExpandRightOnEnterAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeInExpandRightOnEnter', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':enter', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    visibility: 'hidden'
  }), ...useAnimationIncludingChildren(fadeInExpandRight(), options)]), {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
function fadeOutCollapseOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutCollapseOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutCollapse(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
function fadeOutCollapseLeftOnLeaveAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'fadeOutCollapseLeftOnLeave', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)(':leave', [...useAnimationIncludingChildren(fadeOutCollapseLeft(), options)], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1e
    }
  })]);
}
const hueRotate = () => (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animation)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}ms {{delay}}ms', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.keyframes)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  filter: 'hue-rotate(0deg)',
  offset: 0
}), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
  filter: 'hue-rotate(-360deg)',
  offset: 1
})]))]);
const ɵ0$1f = hueRotate;
const DEFAULT_DURATION$1f = 3000;
function hueRotateAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'hueRotate', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 <=> 1', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.useAnimation)(hueRotate())]), {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1f
    }
  })]);
}
const DEFAULT_DURATION$1g = 200;
function rotateAnimation(options) {
  return (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.trigger)(options && options.anchor || 'rotate', [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.state)('0', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    transform: 'rotate(0deg)'
  })), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.state)('1', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.style)({
    transform: 'rotate(' + '{{degrees}}' + 'deg)'
  }), {
    params: {
      degrees: options && options.degrees || 180
    }
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('0 => 1', [...(options && options.animateChildren === 'before' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : []), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}' + 'ms ' + '{{delay}}' + 'ms ' + 'ease')]), ...(!options || !options.animateChildren || options.animateChildren === 'together' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : [])]), ...(options && options.animateChildren === 'after' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : [])], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1g
    }
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.transition)('1 => 0', [...(options && options.animateChildren === 'before' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : []), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.group)([(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  }), (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animate)('{{duration}}' + 'ms ' + '{{delay}}' + 'ms ' + 'ease')]), ...(!options || !options.animateChildren || options.animateChildren === 'together' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : [])]), ...(options && options.animateChildren === 'after' ? [(0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.query)('@*', (0,_angular_animations__WEBPACK_IMPORTED_MODULE_0__.animateChild)(), {
    optional: true
  })] : [])], {
    params: {
      delay: options && options.delay || 0,
      duration: options && options.duration || DEFAULT_DURATION$1g
    }
  })]);
}

/**
 * Generated bundle index. Do not edit.
 */



/***/ }),

/***/ 6079:
/*!**********************************************************!*\
  !*** ./node_modules/@angular/cdk/fesm2020/clipboard.mjs ***!
  \**********************************************************/
/***/ ((__unused_webpack___webpack_module__, __webpack_exports__, __webpack_require__) => {

__webpack_require__.r(__webpack_exports__);
/* harmony export */ __webpack_require__.d(__webpack_exports__, {
/* harmony export */   "CDK_COPY_TO_CLIPBOARD_CONFIG": () => (/* binding */ CDK_COPY_TO_CLIPBOARD_CONFIG),
/* harmony export */   "CdkCopyToClipboard": () => (/* binding */ CdkCopyToClipboard),
/* harmony export */   "Clipboard": () => (/* binding */ Clipboard),
/* harmony export */   "ClipboardModule": () => (/* binding */ ClipboardModule),
/* harmony export */   "PendingCopy": () => (/* binding */ PendingCopy)
/* harmony export */ });
/* harmony import */ var _angular_common__WEBPACK_IMPORTED_MODULE_1__ = __webpack_require__(/*! @angular/common */ 4666);
/* harmony import */ var _angular_core__WEBPACK_IMPORTED_MODULE_0__ = __webpack_require__(/*! @angular/core */ 2560);




/**
 * @license
 * Copyright Google LLC All Rights Reserved.
 *
 * Use of this source code is governed by an MIT-style license that can be
 * found in the LICENSE file at https://angular.io/license
 */
/**
 * A pending copy-to-clipboard operation.
 *
 * The implementation of copying text to the clipboard modifies the DOM and
 * forces a re-layout. This re-layout can take too long if the string is large,
 * causing the execCommand('copy') to happen too long after the user clicked.
 * This results in the browser refusing to copy. This object lets the
 * re-layout happen in a separate tick from copying by providing a copy function
 * that can be called later.
 *
 * Destroy must be called when no longer in use, regardless of whether `copy` is
 * called.
 */
class PendingCopy {
  constructor(text, _document) {
    this._document = _document;
    const textarea = this._textarea = this._document.createElement('textarea');
    const styles = textarea.style;
    // Hide the element for display and accessibility. Set a fixed position so the page layout
    // isn't affected. We use `fixed` with `top: 0`, because focus is moved into the textarea
    // for a split second and if it's off-screen, some browsers will attempt to scroll it into view.
    styles.position = 'fixed';
    styles.top = styles.opacity = '0';
    styles.left = '-999em';
    textarea.setAttribute('aria-hidden', 'true');
    textarea.value = text;
    // Making the textarea `readonly` prevents the screen from jumping on iOS Safari (see #25169).
    textarea.readOnly = true;
    this._document.body.appendChild(textarea);
  }
  /** Finishes copying the text. */
  copy() {
    const textarea = this._textarea;
    let successful = false;
    try {
      // Older browsers could throw if copy is not supported.
      if (textarea) {
        const currentFocus = this._document.activeElement;
        textarea.select();
        textarea.setSelectionRange(0, textarea.value.length);
        successful = this._document.execCommand('copy');
        if (currentFocus) {
          currentFocus.focus();
        }
      }
    } catch {
      // Discard error.
      // Initial setting of {@code successful} will represent failure here.
    }
    return successful;
  }
  /** Cleans up DOM changes used to perform the copy operation. */
  destroy() {
    const textarea = this._textarea;
    if (textarea) {
      textarea.remove();
      this._textarea = undefined;
    }
  }
}

/**
 * @license
 * Copyright Google LLC All Rights Reserved.
 *
 * Use of this source code is governed by an MIT-style license that can be
 * found in the LICENSE file at https://angular.io/license
 */
/**
 * A service for copying text to the clipboard.
 */
class Clipboard {
  constructor(document) {
    this._document = document;
  }
  /**
   * Copies the provided text into the user's clipboard.
   *
   * @param text The string to copy.
   * @returns Whether the operation was successful.
   */
  copy(text) {
    const pendingCopy = this.beginCopy(text);
    const successful = pendingCopy.copy();
    pendingCopy.destroy();
    return successful;
  }
  /**
   * Prepares a string to be copied later. This is useful for large strings
   * which take too long to successfully render and be copied in the same tick.
   *
   * The caller must call `destroy` on the returned `PendingCopy`.
   *
   * @param text The string to copy.
   * @returns the pending copy operation.
   */
  beginCopy(text) {
    return new PendingCopy(text, this._document);
  }
}
Clipboard.ɵfac = function Clipboard_Factory(t) {
  return new (t || Clipboard)(_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵinject"](_angular_common__WEBPACK_IMPORTED_MODULE_1__.DOCUMENT));
};
Clipboard.ɵprov = /* @__PURE__ */_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdefineInjectable"]({
  token: Clipboard,
  factory: Clipboard.ɵfac,
  providedIn: 'root'
});
(function () {
  (typeof ngDevMode === "undefined" || ngDevMode) && _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵsetClassMetadata"](Clipboard, [{
    type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.Injectable,
    args: [{
      providedIn: 'root'
    }]
  }], function () {
    return [{
      type: undefined,
      decorators: [{
        type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.Inject,
        args: [_angular_common__WEBPACK_IMPORTED_MODULE_1__.DOCUMENT]
      }]
    }];
  }, null);
})();

/**
 * @license
 * Copyright Google LLC All Rights Reserved.
 *
 * Use of this source code is governed by an MIT-style license that can be
 * found in the LICENSE file at https://angular.io/license
 */
/** Injection token that can be used to provide the default options to `CdkCopyToClipboard`. */
const CDK_COPY_TO_CLIPBOARD_CONFIG = new _angular_core__WEBPACK_IMPORTED_MODULE_0__.InjectionToken('CDK_COPY_TO_CLIPBOARD_CONFIG');
/**
 * Provides behavior for a button that when clicked copies content into user's
 * clipboard.
 */
class CdkCopyToClipboard {
  constructor(_clipboard, _ngZone, config) {
    this._clipboard = _clipboard;
    this._ngZone = _ngZone;
    /** Content to be copied. */
    this.text = '';
    /**
     * How many times to attempt to copy the text. This may be necessary for longer text, because
     * the browser needs time to fill an intermediate textarea element and copy the content.
     */
    this.attempts = 1;
    /**
     * Emits when some text is copied to the clipboard. The
     * emitted value indicates whether copying was successful.
     */
    this.copied = new _angular_core__WEBPACK_IMPORTED_MODULE_0__.EventEmitter();
    /** Copies that are currently being attempted. */
    this._pending = new Set();
    if (config && config.attempts != null) {
      this.attempts = config.attempts;
    }
  }
  /** Copies the current text to the clipboard. */
  copy(attempts = this.attempts) {
    if (attempts > 1) {
      let remainingAttempts = attempts;
      const pending = this._clipboard.beginCopy(this.text);
      this._pending.add(pending);
      const attempt = () => {
        const successful = pending.copy();
        if (!successful && --remainingAttempts && !this._destroyed) {
          // We use 1 for the timeout since it's more predictable when flushing in unit tests.
          this._currentTimeout = this._ngZone.runOutsideAngular(() => setTimeout(attempt, 1));
        } else {
          this._currentTimeout = null;
          this._pending.delete(pending);
          pending.destroy();
          this.copied.emit(successful);
        }
      };
      attempt();
    } else {
      this.copied.emit(this._clipboard.copy(this.text));
    }
  }
  ngOnDestroy() {
    if (this._currentTimeout) {
      clearTimeout(this._currentTimeout);
    }
    this._pending.forEach(copy => copy.destroy());
    this._pending.clear();
    this._destroyed = true;
  }
}
CdkCopyToClipboard.ɵfac = function CdkCopyToClipboard_Factory(t) {
  return new (t || CdkCopyToClipboard)(_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](Clipboard), _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](_angular_core__WEBPACK_IMPORTED_MODULE_0__.NgZone), _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdirectiveInject"](CDK_COPY_TO_CLIPBOARD_CONFIG, 8));
};
CdkCopyToClipboard.ɵdir = /* @__PURE__ */_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdefineDirective"]({
  type: CdkCopyToClipboard,
  selectors: [["", "cdkCopyToClipboard", ""]],
  hostBindings: function CdkCopyToClipboard_HostBindings(rf, ctx) {
    if (rf & 1) {
      _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵlistener"]("click", function CdkCopyToClipboard_click_HostBindingHandler() {
        return ctx.copy();
      });
    }
  },
  inputs: {
    text: ["cdkCopyToClipboard", "text"],
    attempts: ["cdkCopyToClipboardAttempts", "attempts"]
  },
  outputs: {
    copied: "cdkCopyToClipboardCopied"
  }
});
(function () {
  (typeof ngDevMode === "undefined" || ngDevMode) && _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵsetClassMetadata"](CdkCopyToClipboard, [{
    type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.Directive,
    args: [{
      selector: '[cdkCopyToClipboard]',
      host: {
        '(click)': 'copy()'
      }
    }]
  }], function () {
    return [{
      type: Clipboard
    }, {
      type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.NgZone
    }, {
      type: undefined,
      decorators: [{
        type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.Optional
      }, {
        type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.Inject,
        args: [CDK_COPY_TO_CLIPBOARD_CONFIG]
      }]
    }];
  }, {
    text: [{
      type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.Input,
      args: ['cdkCopyToClipboard']
    }],
    attempts: [{
      type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.Input,
      args: ['cdkCopyToClipboardAttempts']
    }],
    copied: [{
      type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.Output,
      args: ['cdkCopyToClipboardCopied']
    }]
  });
})();

/**
 * @license
 * Copyright Google LLC All Rights Reserved.
 *
 * Use of this source code is governed by an MIT-style license that can be
 * found in the LICENSE file at https://angular.io/license
 */
class ClipboardModule {}
ClipboardModule.ɵfac = function ClipboardModule_Factory(t) {
  return new (t || ClipboardModule)();
};
ClipboardModule.ɵmod = /* @__PURE__ */_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdefineNgModule"]({
  type: ClipboardModule
});
ClipboardModule.ɵinj = /* @__PURE__ */_angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵɵdefineInjector"]({});
(function () {
  (typeof ngDevMode === "undefined" || ngDevMode) && _angular_core__WEBPACK_IMPORTED_MODULE_0__["ɵsetClassMetadata"](ClipboardModule, [{
    type: _angular_core__WEBPACK_IMPORTED_MODULE_0__.NgModule,
    args: [{
      declarations: [CdkCopyToClipboard],
      exports: [CdkCopyToClipboard]
    }]
  }], null, null);
})();

/**
 * @license
 * Copyright Google LLC All Rights Reserved.
 *
 * Use of this source code is governed by an MIT-style license that can be
 * found in the LICENSE file at https://angular.io/license
 */

/**
 * @license
 * Copyright Google LLC All Rights Reserved.
 *
 * Use of this source code is governed by an MIT-style license that can be
 * found in the LICENSE file at https://angular.io/license
 */

/**
 * Generated bundle index. Do not edit.
 */



/***/ })

}]);
//# sourceMappingURL=default-src_app_commons_components_confirm-dialog_confirm-dialog_component_ts-src_app_git_git-e6a4a1.09285c93872bc408.js.map