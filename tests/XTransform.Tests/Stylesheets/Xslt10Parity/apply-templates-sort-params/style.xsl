<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:apply-templates select="library/book"><xsl:sort select="price" data-type="number" order="descending"/><xsl:with-param name="prefix" select="'#'"/></xsl:apply-templates></xsl:template>
<xsl:template match="book"><xsl:param name="prefix"/><xsl:value-of select="concat($prefix, position(), ' ', @id, ' ', price, '&#10;')"/></xsl:template>
</xsl:stylesheet>
