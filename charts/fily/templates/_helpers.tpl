{{- define "fily.fullname" -}}
{{- if contains .Chart.Name .Release.Name -}}{{ .Release.Name | trunc 63 | trimSuffix "-" }}{{- else -}}{{ printf "%s-%s" .Release.Name .Chart.Name | trunc 63 | trimSuffix "-" }}{{- end -}}
{{- end -}}

{{- define "fily.labels" -}}
app.kubernetes.io/name: {{ .Chart.Name }}
app.kubernetes.io/instance: {{ .Release.Name }}
app.kubernetes.io/version: {{ .Chart.AppVersion | quote }}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version }}
{{- end -}}

{{- define "fily.selectorLabels" -}}
app.kubernetes.io/name: {{ .Chart.Name }}
app.kubernetes.io/instance: {{ .Release.Name }}
app.kubernetes.io/component: server
{{- end -}}

{{- define "fily.databaseSecret" -}}
{{- .Values.database.existingSecret | default (printf "%s-database" (include "fily.fullname" .)) -}}
{{- end -}}

{{- define "fily.dataProtectionSecret" -}}
{{- .Values.dataProtection.existingSecret | default (printf "%s-data-protection" (include "fily.fullname" .)) -}}
{{- end -}}

{{- define "fily.blobStore" -}}
{{- if not (has .Values.blobs.store (list "fileSystem" "s3")) -}}
{{- fail "Set blobs.store to fileSystem or s3" -}}
{{- end -}}
{{- .Values.blobs.store -}}
{{- end -}}
