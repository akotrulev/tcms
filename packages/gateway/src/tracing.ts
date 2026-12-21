/** Spans leave the process only when `OTEL_EXPORTER_OTLP_ENDPOINT` names a collector. */
import { trace } from '@opentelemetry/api';
import { OTLPTraceExporter } from '@opentelemetry/exporter-trace-otlp-http';
import { defaultResource, resourceFromAttributes } from '@opentelemetry/resources';
import { BatchSpanProcessor, TracerProvider } from '@opentelemetry/sdk-trace';

export function startTracing(env: Readonly<Record<string, string | undefined>>): () => Promise<void> {
  const endpoint = env['OTEL_EXPORTER_OTLP_ENDPOINT']?.trim();
  if (!endpoint) return () => Promise.resolve();
  const exporter = new OTLPTraceExporter({ url: `${endpoint.replace(/\/+$/, '')}/v1/traces` });
  const service = resourceFromAttributes({ 'service.name': env['OTEL_SERVICE_NAME']?.trim() || 'tcms-gateway' });
  const provider = new TracerProvider({ resource: defaultResource().merge(service), spanProcessors: [new BatchSpanProcessor({ exporter })] });
  trace.setGlobalTracerProvider(provider);
  return async () => {
    // A collector that is gone must not stop the shutdown.
    await provider.shutdown().catch(() => {});
    trace.disable();
  };
}
