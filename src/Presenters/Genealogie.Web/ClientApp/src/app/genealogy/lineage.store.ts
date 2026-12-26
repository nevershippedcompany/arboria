import { computed, inject } from '@angular/core';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';
import { ancestorsOf } from './ancestors';
import { GenealogyStore } from './genealogy.store';
import { bestConnected, BranchKey, isSameBranch, kinshipOf, lineageOf, Scope } from './lineage';

/** Which part of the tree the graph draws: around whom, in which direction, and the branches unfolded. */
export const LineageStore = signalStore(
  withState({ chosenRootId: '', scope: 'close' as Scope, unfolded: [] as BranchKey[] }),
  withComputed(({ chosenRootId }, genealogy = inject(GenealogyStore)) => {
    const kinship = computed(() => {
      const tree = genealogy.tree();
      return tree && kinshipOf(tree);
    });
    return {
      kinship,
      rootId: computed(() => {
        const tree = genealogy.tree();
        if (!tree || genealogy.peopleById().has(chosenRootId())) return chosenRootId();
        return bestConnected(tree, kinship()!);
      }),
    };
  }),
  withComputed(({ kinship, rootId, scope, unfolded }, genealogy = inject(GenealogyStore)) => ({
    lineage: computed(() => {
      const tree = genealogy.tree();
      return tree && lineageOf(tree, kinship()!, rootId(), scope(), unfolded());
    }),
    ancestry: computed(() => {
      const tree = genealogy.tree();
      return tree && ancestorsOf(tree, rootId());
    }),
  })),
  withMethods((store) => {
    const centerOn = (id: string) =>
      patchState(store, { chosenRootId: id, unfolded: [], scope: store.scope() === 'all' ? 'close' : store.scope() });
    return {
      centerOn,
      /** Makes sure a record is drawn: around it when it is out of the part drawn now. */
      reveal(id: string): void {
        if (!store.lineage()?.tree.people.some((person) => person.id === id)) centerOn(id);
      },
      /** Makes sure a record is among the ancestors drawn as a fan: around it when it is not. */
      revealAncestor(id: string): void {
        if (!store.ancestry()?.ancestors.some((ancestor) => ancestor.person.id === id)) centerOn(id);
      },
      show: (scope: Scope) => patchState(store, { scope, unfolded: [] }),
      toggleBranch: (branch: BranchKey) => patchState(store, ({ unfolded }) => ({
        unfolded: unfolded.some((other) => isSameBranch(other, branch)) ? unfolded.filter((other) => !isSameBranch(other, branch)) : [...unfolded, branch],
      })),
    };
  }),
);
