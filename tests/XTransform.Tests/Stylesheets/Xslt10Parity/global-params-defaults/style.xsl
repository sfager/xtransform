<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:param name="p1" select="'default'"/>
<xsl:param name="p2">body-default</xsl:param>
<xsl:variable name="v1" select="concat($p1, '-', $p2)"/>
<xsl:template match="/"><xsl:value-of select="$v1"/>|<xsl:apply-templates select="library/book[1]"><xsl:with-param name="x" select="'passed'"/></xsl:apply-templates></xsl:template>
<xsl:template match="book"><xsl:param name="x" select="'none'"/><xsl:param name="y" select="'dflt'"/><xsl:value-of select="concat($x, ',', $y)"/></xsl:template>
</xsl:stylesheet>
