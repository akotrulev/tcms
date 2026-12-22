import { useMemo } from 'react';
import { useMyCompanyPermissions } from '../api/queries';
import type { CompanyModule } from '../api/types';

export interface Modules {
  /** False until the company permissions read has answered or failed. */
  known: boolean;
  /**
   * Whether to draw the module. False while not known; true after a failed read, as for
   * permissions: the API still refuses.
   */
  isOn: (module: CompanyModule) => boolean;
}

export function useModules(): Modules {
  const { data, isPending } = useMyCompanyPermissions();
  const switches = data?.modules;

  return useMemo(
    () => ({
      known: !isPending,
      isOn: (module) => !isPending && (switches?.[module] ?? true),
    }),
    [isPending, switches],
  );
}
