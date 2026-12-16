package com.tcms.demo;

import java.util.List;
import java.util.UUID;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Query;
import org.springframework.transaction.annotation.Transactional;

@Transactional(readOnly = true)
public interface WidgetRepository extends JpaRepository<WidgetEntity, UUID> {

    // @Query("SELECT ghost FROM Ghost ghost")
    @Query("SELECT w FROM WidgetEntity w WHERE w.name = :name")
    List<WidgetEntity> findNamed(String name);

    @org.springframework.data.jpa.repository.Query(nativeQuery = true, value = """
            SELECT id
              FROM widget
             WHERE name LIKE :prefix || '%'
            """)
    List<UUID> idsStartingWith(String prefix);
}
